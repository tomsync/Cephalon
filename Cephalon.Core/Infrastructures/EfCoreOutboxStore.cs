using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Cephalon.Core.Infrastructures;

public sealed class EfCoreOutboxStore : IOutboxStore
{
    private readonly WriteDbContext _db;
    public EfCoreOutboxStore(WriteDbContext db) => _db = db;

    public Task EnqueueAsync(IEnumerable<OutboxEnvelope> envs, CancellationToken ct)
    {
        foreach (var e in envs)
        {
            _db.Outbox.Add(new OutboxMessageEntity
            {
                Id = e.Id,
                OccurredAt = e.OccurredAt,
                Type = e.Type,
                Payload = e.Payload,
                CorrelationId = e.CorrelationId,
                TenantId = e.TenantId
            });
        }
        return Task.CompletedTask; // save อยู่ใน middleware
    }

    public async Task<IReadOnlyList<OutboxEnvelope>> DequeueBatchAsync(int take, CancellationToken ct)
    {
        var rows = await _db.Outbox.Where(x => x.ProcessedAt == null)
            .OrderBy(x => x.OccurredAt)
            .Take(take)
            .ToListAsync(ct);

        return rows.Select(x => new OutboxEnvelope(
            x.Id, x.OccurredAt, x.Type, x.Payload, x.CorrelationId, x.TenantId)).ToList();
    }

    public async Task MarkProcessedAsync(IEnumerable<OutboxEnvelope> processed, CancellationToken ct)
    {
        var ids = processed.Select(x => x.Id).ToArray();
        var rows = await _db.Outbox.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        foreach (var r in rows) { r.ProcessedAt = now; r.Error = null; }
        await _db.SaveChangesAsync(ct);
    }

    public async Task MarkFailedAsync(OutboxEnvelope failed, string error, CancellationToken ct)
    {
        var row = await _db.Outbox.FirstOrDefaultAsync(x => x.Id == failed.Id, ct);
        if (row == null) return;
        row.Error = error;
        await _db.SaveChangesAsync(ct);
    }
}