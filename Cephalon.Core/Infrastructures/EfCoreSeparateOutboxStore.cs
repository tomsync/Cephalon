using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Core.Infrastructures;

public sealed class EfCoreSeparateOutboxStore : IOutboxStore, ILeasedOutboxStore, IOutboxMaintenance
{
    private readonly OutboxDbContext _db;

    public EfCoreSeparateOutboxStore(OutboxDbContext db)
    {
        _db = db;
    }

    public OutboxCommitMode CommitMode => OutboxCommitMode.AfterWriteCommit;

    public async Task EnqueueAsync(IEnumerable<OutboxEnvelope> envs, CancellationToken ct)
    {
        _db.Outbox.AddRange(envs.Select(e => new OutboxMessageEntity
        {
            Id = e.Id,
            OccurredAt = e.OccurredAt,
            Type = e.Type,
            Payload = e.Payload,
            CorrelationId = e.CorrelationId,
            TenantId = e.TenantId
        }));

        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OutboxEnvelope>> DequeueBatchAsync(int take, CancellationToken ct)
    {
        var rows = await _db.Outbox.Where(x => x.ProcessedAt == null)
            .AsNoTracking()
            .OrderBy(x => x.OccurredAt)
            .Take(take)
            .ToListAsync(ct);

        return rows.Select(x => new OutboxEnvelope(
            x.Id, x.OccurredAt, x.Type, x.Payload, x.CorrelationId, x.TenantId)).ToList();
    }

    public Task<IOutboxBatchLease> LeaseBatchAsync(int take, CancellationToken ct)
        => EfCoreOutboxLeaseFactory.CreateAsync(_db, _db.Outbox, this, take, ct);

    public async Task MarkProcessedAsync(IEnumerable<OutboxEnvelope> processed, CancellationToken ct)
    {
        var ids = processed.Select(x => x.Id).ToArray();
        if (ids.Length == 0)
            return;

        var now = DateTimeOffset.UtcNow;

        await _db.Outbox
            .Where(x => ids.Contains(x.Id))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.ProcessedAt, now)
                    .SetProperty(row => row.Error, static _ => null),
                ct);
    }

    public async Task MarkFailedAsync(IEnumerable<OutboxFailure> failed, CancellationToken ct)
    {
        var failures = failed.ToArray();
        if (failures.Length == 0)
            return;

        var errorsById = failures.ToDictionary(x => x.Envelope.Id, x => x.Error);
        var ids = errorsById.Keys.ToArray();
        var rows = await _db.Outbox.Where(x => ids.Contains(x.Id)).ToListAsync(ct);

        foreach (var row in rows)
        {
            if (errorsById.TryGetValue(row.Id, out var error))
                row.Error = error;
        }

        await _db.SaveChangesAsync(ct);
    }

    public Task<int> DeleteProcessedMessagesAsync(DateTimeOffset processedBeforeUtc, int maxCount, CancellationToken ct)
        => OutboxMaintenanceOperations.DeleteProcessedMessagesAsync(_db, _db.Outbox, processedBeforeUtc, maxCount, ct);
}
