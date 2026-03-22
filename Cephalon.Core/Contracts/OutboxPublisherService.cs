using Cephalon.Core.Interfaces;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Snowfake.ix;
using System.Collections.Concurrent;
using System.Text.Json;
using Wolverine;

namespace Cephalon.Core.Contracts;

public sealed class OutboxPublisherService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxPublisherService> _logger;
    private readonly OutboxPublisherState _publisherState;
    private bool _hasDedicatedTenantCache;
    private DateTimeOffset _dedicatedTenantCacheExpiresAt = DateTimeOffset.MinValue;
    private TenantContext[] _cachedDedicatedTenants = [];

    public OutboxPublisherService(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxPublisherService> logger,
        OutboxPublisherState publisherState)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _publisherState = publisherState;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var failureDelayMs = 5000;

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var opt = scope.ServiceProvider.GetRequiredService<IOptions<OutboxOptions>>().Value;
                failureDelayMs = Math.Max(0, opt.FailureDelayMs);
                var didWork = await ProcessOutboxScopeAsync(TenantContext.Disabled, opt, stoppingToken);
                if (await ProcessDedicatedTenantOutboxesAsync(scope.ServiceProvider, opt, stoppingToken))
                    didWork = true;

                if (!didWork)
                {
                    _publisherState.MarkHeartbeat();
                    if (opt.EmptyBatchDelayMs > 0)
                        await Task.Delay(opt.EmptyBatchDelayMs, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _publisherState.MarkFailure(ex);
                _logger.LogWarning(ex, "Outbox publisher iteration failed. Retrying in {DelayMs} ms.", failureDelayMs);

                if (failureDelayMs > 0)
                    await Task.Delay(failureDelayMs, stoppingToken);
            }
        }
    }

    private static async Task<OutboxPublishResult> PublishAsync(
        OutboxEnvelope item,
        IMessageBus bus,
        IOutboxTypeMap? typeMap,
        ITenantRegistryStore? tenantRegistryStore,
        ITenantContextAccessor? tenantContextAccessor,
        CancellationToken ct = default)
    {
        try
        {
            if (typeMap is null || !typeMap.TryResolve(item.Type, out var clrType))
                return OutboxPublishResult.Fail(item, $"Outbox type not mapped: {item.Type}");

            var payload = JsonSerializer.Deserialize(item.Payload, clrType);
            if (payload is null)
                return OutboxPublishResult.Fail(item, $"Outbox payload deserialization returned null: {item.Type}");

            await PublishWithinTenantScopeAsync(payload, item, bus, tenantRegistryStore, tenantContextAccessor, ct);
            return OutboxPublishResult.Success(item);
        }
        catch (Exception ex)
        {
            return OutboxPublishResult.Fail(item, ex.Message);
        }
    }

    private async Task<bool> ProcessDedicatedTenantOutboxesAsync(
        IServiceProvider serviceProvider,
        OutboxOptions opt,
        CancellationToken stoppingToken)
    {
        var multiTenancySettings = serviceProvider.GetService<IOptions<MultiTenancySettings>>()?.Value ?? new MultiTenancySettings();
        if (!multiTenancySettings.Enabled)
            return false;

        var tenantRegistryStore = serviceProvider.GetService<ITenantRegistryStore>();
        if (tenantRegistryStore is null)
            return false;

        var dedicatedTenants = await GetDedicatedTenantsAsync(tenantRegistryStore, opt, stoppingToken);
        var processedAny = false;

        foreach (var tenantContext in dedicatedTenants.Where(tenantContext => ShouldProcessDedicatedTenant(opt, tenantContext)))
        {
            if (await ProcessOutboxScopeAsync(tenantContext, opt, stoppingToken))
                processedAny = true;
        }

        return processedAny;
    }

    private async Task<IReadOnlyList<TenantContext>> GetDedicatedTenantsAsync(
        ITenantRegistryStore tenantRegistryStore,
        OutboxOptions options,
        CancellationToken cancellationToken)
    {
        var refreshDelayMs = Math.Max(0, options.DedicatedTenantRefreshDelayMs);
        var now = DateTimeOffset.UtcNow;

        if (refreshDelayMs > 0 &&
            _hasDedicatedTenantCache &&
            now < _dedicatedTenantCacheExpiresAt)
        {
            return _cachedDedicatedTenants;
        }

        var dedicatedTenants = (await tenantRegistryStore.ListDedicatedTenantsAsync(cancellationToken)).ToArray();
        _hasDedicatedTenantCache = true;
        _cachedDedicatedTenants = dedicatedTenants;
        _dedicatedTenantCacheExpiresAt = refreshDelayMs == 0
            ? DateTimeOffset.MinValue
            : now.AddMilliseconds(refreshDelayMs);

        return dedicatedTenants;
    }

    private async Task<bool> ProcessOutboxScopeAsync(
        TenantContext tenantContext,
        OutboxOptions opt,
        CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var serviceProvider = scope.ServiceProvider;
        var tenantContextAccessor = serviceProvider.GetService<ITenantContextAccessor>();
        using var tenantScope = tenantContextAccessor?.Use(tenantContext);

        var store = serviceProvider.GetRequiredService<IOutboxStore>();
        var bus = serviceProvider.GetRequiredService<IMessageBus>();
        var typeMap = serviceProvider.GetService<IOutboxTypeMap>();
        var tenantRegistryStore = serviceProvider.GetService<ITenantRegistryStore>();
        var lease = store is ILeasedOutboxStore leasedStore
            ? await leasedStore.LeaseBatchAsync(opt.BatchSize, stoppingToken)
            : new StoreBackedOutboxBatchLease(await store.DequeueBatchAsync(opt.BatchSize, stoppingToken), store);

        await using (lease)
        {
            var batch = lease.Messages;
            if (batch.Count == 0)
                return false;

            var published = new ConcurrentQueue<OutboxEnvelope>();
            var failed = new ConcurrentQueue<OutboxFailure>();
            var maxConcurrency = Math.Max(1, opt.MaxConcurrentPublishes);

            if (maxConcurrency == 1 || batch.Count == 1)
            {
                foreach (var item in batch)
                {
                    var result = await PublishAsync(item, bus, typeMap, tenantRegistryStore, tenantContextAccessor, stoppingToken);
                    if (result.Failure is null)
                        published.Enqueue(result.Envelope);
                    else
                        failed.Enqueue(result.Failure);
                }
            }
            else
            {
                await Parallel.ForEachAsync(
                    batch,
                    new ParallelOptions
                    {
                        CancellationToken = stoppingToken,
                        MaxDegreeOfParallelism = Math.Min(maxConcurrency, batch.Count)
                    },
                    async (item, ct) =>
                    {
                        var result = await PublishAsync(item, bus, typeMap, tenantRegistryStore, tenantContextAccessor, ct);
                        if (result.Failure is null)
                            published.Enqueue(result.Envelope);
                        else
                            failed.Enqueue(result.Failure);
                    });
            }

            await lease.CompleteAsync(published, failed, stoppingToken);
            _publisherState.MarkHeartbeat();
            return true;
        }
    }

    private static bool ShouldProcessDedicatedTenant(OutboxOptions options, TenantContext tenantContext)
    {
        if (!tenantContext.uses_dedicated_database)
            return false;

        return options.Provider switch
        {
            OutboxProvider.EfCoreSameDb => TenantDatabaseRole.TryGetRoute(tenantContext.database_routes, "WriteDb", out var writeRoute) && writeRoute.enabled,
            OutboxProvider.EfCoreSeparateDb => TenantDatabaseRole.TryGetRoute(tenantContext.database_routes, "OutboxDb", out var outboxRoute) && outboxRoute.enabled,
            _ => false
        };
    }

    private static async Task PublishWithinTenantScopeAsync(
        object payload,
        OutboxEnvelope item,
        IMessageBus bus,
        ITenantRegistryStore? tenantRegistryStore,
        ITenantContextAccessor? tenantContextAccessor,
        CancellationToken ct)
    {
        if (tenantRegistryStore is null
            || tenantContextAccessor is null
            || string.IsNullOrWhiteSpace(item.TenantId)
            || !SfidParser.TryParse<Sfid>(item.TenantId, out var tenantId))
        {
            await bus.PublishAsync(payload);
            return;
        }

        var tenantContext = await tenantRegistryStore.GetTenantContextAsync(tenantId, ct)
            ?? TenantContext.Unresolved(enabled: true);

        using var tenantScope = tenantContextAccessor.Use(tenantContext);
        await bus.PublishAsync(payload);
    }

    private readonly record struct OutboxPublishResult(OutboxEnvelope Envelope, OutboxFailure? Failure)
    {
        public static OutboxPublishResult Success(OutboxEnvelope envelope) => new(envelope, null);
        public static OutboxPublishResult Fail(OutboxEnvelope envelope, string error) => new(envelope, new OutboxFailure(envelope, error));
    }
}
