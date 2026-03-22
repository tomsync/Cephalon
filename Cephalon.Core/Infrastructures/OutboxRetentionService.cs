using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cephalon.Core.Infrastructures;

public sealed class OutboxRetentionService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxRetentionService> _logger;
    private bool _hasDedicatedTenantCache;
    private DateTimeOffset _dedicatedTenantCacheExpiresAt = DateTimeOffset.MinValue;
    private TenantContext[] _cachedDedicatedTenants = [];

    public OutboxRetentionService(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxRetentionService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var cleanupIntervalMs = 300000;
            var failureDelayMs = 5000;

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var options = scope.ServiceProvider.GetRequiredService<IOptions<OutboxOptions>>().Value;
                cleanupIntervalMs = Math.Max(1000, options.CleanupIntervalMs);
                failureDelayMs = Math.Max(0, options.FailureDelayMs);

                if (ShouldRunCleanup(options))
                {
                    var deletedCount = await CleanupOutboxScopeAsync(TenantContext.Disabled, options, stoppingToken);
                    deletedCount += await CleanupDedicatedTenantOutboxesAsync(scope.ServiceProvider, options, stoppingToken);

                    if (deletedCount > 0)
                    {
                        _logger.LogInformation(
                            "Deleted {Count} processed outbox message(s) older than {RetentionHours} hour(s).",
                            deletedCount,
                            options.ProcessedMessageRetentionHours);
                    }
                }

                await Task.Delay(cleanupIntervalMs, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Outbox retention iteration failed. Retrying in {DelayMs} ms.", failureDelayMs);

                if (failureDelayMs > 0)
                    await Task.Delay(failureDelayMs, stoppingToken);
            }
        }
    }

    private async Task<int> CleanupDedicatedTenantOutboxesAsync(
        IServiceProvider serviceProvider,
        OutboxOptions options,
        CancellationToken cancellationToken)
    {
        var multiTenancySettings = serviceProvider.GetService<IOptions<MultiTenancySettings>>()?.Value ?? new MultiTenancySettings();
        if (!multiTenancySettings.Enabled)
            return 0;

        var tenantRegistryStore = serviceProvider.GetService<ITenantRegistryStore>();
        if (tenantRegistryStore is null)
            return 0;

        var dedicatedTenants = await GetDedicatedTenantsAsync(tenantRegistryStore, options, cancellationToken);
        var deletedCount = 0;

        foreach (var tenantContext in dedicatedTenants.Where(tenantContext => ShouldProcessDedicatedTenant(options, tenantContext)))
            deletedCount += await CleanupOutboxScopeAsync(tenantContext, options, cancellationToken);

        return deletedCount;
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

    private async Task<int> CleanupOutboxScopeAsync(
        TenantContext tenantContext,
        OutboxOptions options,
        CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var serviceProvider = scope.ServiceProvider;
        var tenantContextAccessor = serviceProvider.GetService<ITenantContextAccessor>();
        using var tenantScope = tenantContextAccessor?.Use(tenantContext);

        if (serviceProvider.GetService<IOutboxStore>() is not IOutboxMaintenance maintenance)
            return 0;

        var deletedCount = 0;
        var batchSize = Math.Max(1, options.CleanupBatchSize);
        var maxBatches = Math.Max(1, options.CleanupMaxBatchesPerIteration);
        var retentionHours = Math.Max(1, options.ProcessedMessageRetentionHours);
        var processedBeforeUtc = DateTimeOffset.UtcNow.AddHours(-retentionHours);

        for (var batchNumber = 0; batchNumber < maxBatches; batchNumber++)
        {
            var deletedBatch = await maintenance.DeleteProcessedMessagesAsync(processedBeforeUtc, batchSize, cancellationToken);
            deletedCount += deletedBatch;

            if (deletedBatch < batchSize)
                break;
        }

        return deletedCount;
    }

    private static bool ShouldRunCleanup(OutboxOptions options)
        => options.EnableProcessedMessageCleanup
            && options.ProcessedMessageRetentionHours > 0
            && options.CleanupBatchSize > 0
            && options.CleanupMaxBatchesPerIteration > 0;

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
}
