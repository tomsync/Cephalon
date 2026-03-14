using Cephalon.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Text.Json;
using Wolverine;

namespace Cephalon.Core.Contracts;

public sealed class OutboxPublisherService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public OutboxPublisherService(IServiceScopeFactory scopeFactory)
        => _scopeFactory = scopeFactory;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            using var scope = _scopeFactory.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IOutboxStore>();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            var opt = scope.ServiceProvider.GetRequiredService<IOptions<OutboxOptions>>().Value;
            var typeMap = scope.ServiceProvider.GetService<IOutboxTypeMap>();

            var batch = await store.DequeueBatchAsync(opt.BatchSize, stoppingToken);
            if (batch.Count == 0)
            {
                if (opt.EmptyBatchDelayMs > 0)
                    await Task.Delay(opt.EmptyBatchDelayMs, stoppingToken);
                continue;
            }

            var published = new List<OutboxEnvelope>();

            foreach (var item in batch)
            {
                try
                {
                    if (typeMap is null || !typeMap.TryResolve(item.Type, out var clrType))
                    {
                        await store.MarkFailedAsync(item, $"Outbox type not mapped: {item.Type}", stoppingToken);
                        continue;
                    }

                    var payload = JsonSerializer.Deserialize(item.Payload, clrType);
                    if (payload is null)
                    {
                        await store.MarkFailedAsync(item, $"Outbox payload deserialization returned null: {item.Type}", stoppingToken);
                        continue;
                    }

                    await bus.PublishAsync(payload);
                    published.Add(item);
                }
                catch (Exception ex)
                {
                    await store.MarkFailedAsync(item, ex.Message, stoppingToken);
                }
            }

            if (published.Count > 0)
                await store.MarkProcessedAsync(published, stoppingToken);
        }
    }
}
