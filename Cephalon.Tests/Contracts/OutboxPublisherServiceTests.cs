using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using System.Reflection;
using System.Text.Json;
using Wolverine;

namespace Cephalon.Tests.Contracts;

public class OutboxPublisherServiceTests
{
    [Fact]
    public async Task ExecuteAsync_ShouldBatchProcessedAndFailedMessages_PerPollingIteration()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var batch = new[]
        {
            CreateEnvelope("missing-type", "Missing.Type"),
            CreateEnvelope("boom", typeof(string).FullName!),
            CreateEnvelope("ok", typeof(string).FullName!)
        };

        var store = new RecordingOutboxStore(batch, cts, cancelAfterFailures: true);
        var bus = new Mock<IMessageBus>();
        bus.Setup(x => x.PublishAsync(It.Is<object>(message => Equals(message, "boom")), It.IsAny<DeliveryOptions>()))
            .Throws(new InvalidOperationException("publish failed"));

        var typeMap = new OutboxTypeMap()
            .Register<string>();

        var services = new ServiceCollection();
        services.AddSingleton<IOutboxStore>(store);
        services.AddSingleton<IMessageBus>(bus.Object);
        services.AddSingleton<IOutboxTypeMap>(typeMap);
        services.AddSingleton<IOptions<OutboxOptions>>(Options.Create(new OutboxOptions
        {
            BatchSize = 10,
            EmptyBatchDelayMs = 0,
            FailureDelayMs = 0
        }));

        await using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var service = new OutboxPublisherService(scopeFactory, NullLogger<OutboxPublisherService>.Instance, new OutboxPublisherState());

        await RunUntilCancelledAsync(service, cts.Token);

        store.MarkProcessedCalls.Should().Be(1);
        store.Processed.Should().ContainSingle();
        store.Processed[0].Id.Should().Be(batch[2].Id);

        store.MarkFailedCalls.Should().Be(1);
        store.Failed.Should().HaveCount(2);
        store.Failed.Select(x => x.Envelope.Id).Should().BeEquivalentTo([batch[0].Id, batch[1].Id]);
        store.Failed.Select(x => x.Error).Should().Contain(error => error.Contains("Missing.Type", StringComparison.Ordinal));
        store.Failed.Select(x => x.Error).Should().Contain("publish failed");

        bus.Verify(x => x.PublishAsync(It.IsAny<object>(), It.IsAny<DeliveryOptions>()), Times.Exactly(2));
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReuseDedicatedTenantSnapshot_WithinRefreshWindow()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var store = new EmptyOutboxStore(cts, cancelAfterDequeues: 3);
        var tenantRegistryStore = new Mock<ITenantRegistryStore>();
        tenantRegistryStore
            .Setup(x => x.ListDedicatedTenantsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var services = new ServiceCollection();
        services.AddSingleton<IOutboxStore>(store);
        services.AddSingleton(Mock.Of<IMessageBus>());
        services.AddSingleton<IOptions<OutboxOptions>>(Options.Create(new OutboxOptions
        {
            BatchSize = 10,
            EmptyBatchDelayMs = 0,
            FailureDelayMs = 0,
            DedicatedTenantRefreshDelayMs = 60000
        }));
        services.AddSingleton<IOptions<MultiTenancySettings>>(Options.Create(new MultiTenancySettings
        {
            Enabled = true
        }));
        services.AddSingleton(tenantRegistryStore.Object);

        await using var serviceProvider = services.BuildServiceProvider();
        var scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
        var service = new OutboxPublisherService(scopeFactory, NullLogger<OutboxPublisherService>.Instance, new OutboxPublisherState());

        await RunUntilCancelledAsync(service, cts.Token);

        tenantRegistryStore.Verify(x => x.ListDedicatedTenantsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static OutboxEnvelope CreateEnvelope(string payload, string type)
        => new(
            GuidGenerator.NewGuid(),
            DateTimeOffset.UtcNow,
            type,
            JsonSerializer.Serialize(payload));

    private static Task RunUntilCancelledAsync(OutboxPublisherService service, CancellationToken ct)
    {
        var executeAsync = typeof(OutboxPublisherService).GetMethod("ExecuteAsync", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Unable to locate ExecuteAsync on OutboxPublisherService.");

        return (Task)(executeAsync.Invoke(service, [ct])
            ?? throw new InvalidOperationException("ExecuteAsync returned null."));
    }

    private sealed class RecordingOutboxStore : IOutboxStore
    {
        private readonly IReadOnlyList<OutboxEnvelope> _batch;
        private readonly CancellationTokenSource _cts;
        private readonly bool _cancelAfterFailures;
        private int _dequeueCount;

        public RecordingOutboxStore(
            IReadOnlyList<OutboxEnvelope> batch,
            CancellationTokenSource cts,
            bool cancelAfterFailures)
        {
            _batch = batch;
            _cts = cts;
            _cancelAfterFailures = cancelAfterFailures;
        }

        public OutboxCommitMode CommitMode => OutboxCommitMode.AfterWriteCommit;
        public int MarkProcessedCalls { get; private set; }
        public int MarkFailedCalls { get; private set; }
        public List<OutboxEnvelope> Processed { get; } = [];
        public List<OutboxFailure> Failed { get; } = [];

        public Task EnqueueAsync(IEnumerable<OutboxEnvelope> envelopes, CancellationToken ct)
            => Task.CompletedTask;

        public Task<IReadOnlyList<OutboxEnvelope>> DequeueBatchAsync(int take, CancellationToken ct)
        {
            _dequeueCount++;
            return Task.FromResult<IReadOnlyList<OutboxEnvelope>>(_dequeueCount == 1 ? _batch : Array.Empty<OutboxEnvelope>());
        }

        public Task MarkProcessedAsync(IEnumerable<OutboxEnvelope> processed, CancellationToken ct)
        {
            MarkProcessedCalls++;
            Processed.AddRange(processed);

            if (!_cancelAfterFailures)
                _cts.Cancel();

            return Task.CompletedTask;
        }

        public Task MarkFailedAsync(IEnumerable<OutboxFailure> failed, CancellationToken ct)
        {
            MarkFailedCalls++;
            Failed.AddRange(failed);

            if (_cancelAfterFailures)
                _cts.Cancel();

            return Task.CompletedTask;
        }
    }

    private sealed class EmptyOutboxStore : IOutboxStore
    {
        private readonly CancellationTokenSource _cts;
        private readonly int _cancelAfterDequeues;
        private int _dequeueCount;

        public EmptyOutboxStore(CancellationTokenSource cts, int cancelAfterDequeues)
        {
            _cts = cts;
            _cancelAfterDequeues = cancelAfterDequeues;
        }

        public OutboxCommitMode CommitMode => OutboxCommitMode.AfterWriteCommit;

        public Task EnqueueAsync(IEnumerable<OutboxEnvelope> envelopes, CancellationToken ct)
            => Task.CompletedTask;

        public Task<IReadOnlyList<OutboxEnvelope>> DequeueBatchAsync(int take, CancellationToken ct)
        {
            _dequeueCount++;
            if (_dequeueCount >= _cancelAfterDequeues)
                _cts.Cancel();

            return Task.FromResult<IReadOnlyList<OutboxEnvelope>>(Array.Empty<OutboxEnvelope>());
        }

        public Task MarkProcessedAsync(IEnumerable<OutboxEnvelope> processed, CancellationToken ct)
            => Task.CompletedTask;

        public Task MarkFailedAsync(IEnumerable<OutboxFailure> failed, CancellationToken ct)
            => Task.CompletedTask;
    }
}
