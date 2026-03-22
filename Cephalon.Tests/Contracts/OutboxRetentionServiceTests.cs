using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Snowfake.ix;
using System.Reflection;

namespace Cephalon.Tests.Contracts;

public sealed class OutboxRetentionServiceTests
{
    [Fact]
    public async Task ExecuteAsync_ShouldDeleteProcessedMessages_InConfiguredBatches()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var store = new RecordingOutboxMaintenanceStore(cts, [1000, 1000, 250]);
        var services = new ServiceCollection();
        services.AddSingleton<IOutboxStore>(store);
        services.AddSingleton<IOptions<OutboxOptions>>(Options.Create(new OutboxOptions
        {
            EnableProcessedMessageCleanup = true,
            ProcessedMessageRetentionHours = 24,
            CleanupIntervalMs = 1000,
            CleanupBatchSize = 1000,
            CleanupMaxBatchesPerIteration = 10,
            FailureDelayMs = 0
        }));

        await using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var service = new OutboxRetentionService(scopeFactory, NullLogger<OutboxRetentionService>.Instance);

        await RunUntilCancelledAsync(service, cts.Token);

        store.DeleteCalls.Should().HaveCount(3);
        store.DeleteCalls.Select(x => x.maxCount).Should().OnlyContain(x => x == 1000);
        store.DeleteCalls[0].processedBeforeUtc.Should().BeCloseTo(DateTimeOffset.UtcNow.AddHours(-24), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldSkipCleanup_WhenDisabled()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var store = new RecordingOutboxMaintenanceStore(cts, []);
        var services = new ServiceCollection();
        services.AddSingleton<IOutboxStore>(store);
        services.AddSingleton<IOptions<OutboxOptions>>(Options.Create(new OutboxOptions
        {
            EnableProcessedMessageCleanup = false,
            CleanupIntervalMs = 1000,
            FailureDelayMs = 0
        }));

        await using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var service = new OutboxRetentionService(scopeFactory, NullLogger<OutboxRetentionService>.Instance);

        cts.CancelAfter(200);
        await RunUntilCancelledAsync(service, cts.Token);

        store.DeleteCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReuseDedicatedTenantSnapshot_WithinRefreshWindow()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var store = new RecordingOutboxMaintenanceStore(cts, []);
        var tenantRegistryStore = new Mock<ITenantRegistryStore>();
        tenantRegistryStore
            .Setup(x => x.ListDedicatedTenantsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new TenantContext(
                    enabled: true,
                    resolved: true,
                    tenant_id: Sfid.FromInt64(1),
                    slug: "tenant-1",
                    normalized_slug: "tenant-1",
                    display_name: "Tenant 1",
                    owner_user_id: null,
                    matched_host: null,
                    is_system_owned_domain: false,
                    deployment_mode: TenantDeploymentMode.DedicatedDatabase,
                    database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase))
            ]);

        var services = new ServiceCollection();
        services.AddSingleton<IOutboxStore>(store);
        services.AddSingleton(tenantRegistryStore.Object);
        services.AddSingleton<IOptions<OutboxOptions>>(Options.Create(new OutboxOptions
        {
            EnableProcessedMessageCleanup = true,
            ProcessedMessageRetentionHours = 24,
            CleanupIntervalMs = 1000,
            CleanupBatchSize = 1000,
            CleanupMaxBatchesPerIteration = 1,
            DedicatedTenantRefreshDelayMs = 60000,
            FailureDelayMs = 0
        }));
        services.AddSingleton<IOptions<MultiTenancySettings>>(Options.Create(new MultiTenancySettings
        {
            Enabled = true
        }));

        await using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var service = new OutboxRetentionService(scopeFactory, NullLogger<OutboxRetentionService>.Instance);

        cts.CancelAfter(200);
        await RunUntilCancelledAsync(service, cts.Token);

        tenantRegistryStore.Verify(x => x.ListDedicatedTenantsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Task RunUntilCancelledAsync(OutboxRetentionService service, CancellationToken ct)
    {
        var executeAsync = typeof(OutboxRetentionService).GetMethod("ExecuteAsync", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Unable to locate ExecuteAsync on OutboxRetentionService.");

        return (Task)(executeAsync.Invoke(service, [ct])
            ?? throw new InvalidOperationException("ExecuteAsync returned null."));
    }

    private sealed class RecordingOutboxMaintenanceStore : IOutboxStore, IOutboxMaintenance
    {
        private readonly Queue<int> _deleteResults;
        private readonly CancellationTokenSource _cts;

        public RecordingOutboxMaintenanceStore(CancellationTokenSource cts, IEnumerable<int> deleteResults)
        {
            _cts = cts;
            _deleteResults = new Queue<int>(deleteResults);
        }

        public OutboxCommitMode CommitMode => OutboxCommitMode.AfterWriteCommit;
        public List<(DateTimeOffset processedBeforeUtc, int maxCount)> DeleteCalls { get; } = [];

        public Task EnqueueAsync(IEnumerable<OutboxEnvelope> envelopes, CancellationToken ct)
            => Task.CompletedTask;

        public Task<IReadOnlyList<OutboxEnvelope>> DequeueBatchAsync(int take, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<OutboxEnvelope>>(Array.Empty<OutboxEnvelope>());

        public Task MarkProcessedAsync(IEnumerable<OutboxEnvelope> processed, CancellationToken ct)
            => Task.CompletedTask;

        public Task MarkFailedAsync(IEnumerable<OutboxFailure> failed, CancellationToken ct)
            => Task.CompletedTask;

        public Task<int> DeleteProcessedMessagesAsync(DateTimeOffset processedBeforeUtc, int maxCount, CancellationToken ct)
        {
            DeleteCalls.Add((processedBeforeUtc, maxCount));

            var result = _deleteResults.Count > 0 ? _deleteResults.Dequeue() : 0;
            if (_deleteResults.Count == 0)
                _cts.Cancel();

            return Task.FromResult(result);
        }
    }
}
