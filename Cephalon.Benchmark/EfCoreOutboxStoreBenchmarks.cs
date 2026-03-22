using BenchmarkDotNet.Attributes;
using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Extensions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Benchmark;

[MemoryDiagnoser]
[ShortRunJob]
public class EfCoreOutboxStoreBenchmarks
{
    private const int SeedSize = 500;
    private readonly IReadOnlyList<OutboxEnvelope> _batch;
    private SqliteConnection _connection = null!;
    private DbContextOptions<OutboxDbContext> _dbOptions = null!;

    public EfCoreOutboxStoreBenchmarks()
    {
        var occurredAt = DateTimeOffset.UtcNow;
        _batch = Enumerable.Range(0, SeedSize)
            .Select(index => new OutboxEnvelope(
                GuidGenerator.NewGuid(),
                occurredAt.AddMilliseconds(index),
                $"event-{index}",
                $$"""{"index":{{index}}}"""))
            .ToArray();
    }

    [GlobalSetup]
    public void GlobalSetup()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _dbOptions = new DbContextOptionsBuilder<OutboxDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var dbContext = new OutboxDbContext(_dbOptions);
        dbContext.Database.EnsureCreated();
    }

    [IterationSetup]
    public void IterationSetup()
    {
        using var dbContext = new OutboxDbContext(_dbOptions);
        dbContext.Outbox.ExecuteDelete();
        dbContext.Outbox.AddRange(_batch.Select(envelope => new OutboxMessageEntity
        {
            Id = envelope.Id,
            OccurredAt = envelope.OccurredAt,
            Type = envelope.Type,
            Payload = envelope.Payload,
            CorrelationId = envelope.CorrelationId,
            TenantId = envelope.TenantId,
            ProcessedAt = null,
            Error = "seed-error"
        }));

        dbContext.SaveChanges();
    }

    [GlobalCleanup]
    public void GlobalCleanup()
    {
        _connection.Dispose();
    }

    [Benchmark(Baseline = true)]
    public async Task LegacyMarkProcessedAsync()
    {
        await using var dbContext = new OutboxDbContext(_dbOptions);
        var ids = _batch.Select(x => x.Id).ToArray();
        var rows = await dbContext.Outbox
            .Where(x => ids.Contains(x.Id))
            .ToListAsync();
        var now = DateTimeOffset.UtcNow;

        foreach (var row in rows)
        {
            row.ProcessedAt = now;
            row.Error = null;
        }

        await dbContext.SaveChangesAsync();
    }

    [Benchmark]
    public async Task OptimizedMarkProcessedAsync()
    {
        await using var dbContext = new OutboxDbContext(_dbOptions);
        var store = new EfCoreSeparateOutboxStore(dbContext);
        await store.MarkProcessedAsync(_batch, CancellationToken.None);
    }
}
