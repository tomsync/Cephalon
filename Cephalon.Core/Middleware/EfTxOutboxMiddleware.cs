using Cephalon.Core.Behaviors;
using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Text.Json;
using Wolverine;
using Wolverine.Middleware;
using Wolverine.Runtime;

namespace Cephalon.Core.Middleware;

public class EfTxOutboxMiddleware
{
    public async Task FinallyAsync(
        WriteDbContext writeDb,
        IOutboxCollector collector,
        IOutboxStore store,
        Envelope envelope,              // ของ Wolverine
        CancellationToken ct)
    {
        // NOTE: FinallyAsync จะถูกเรียกใน finally หลัง handler
        // เราจะทำ commit/rollback ด้วย pattern ที่ชัดเจนกว่าโดยใช้ Before/Finally คู่กัน
    }

    public static async Task<(IsolationLevel, bool)> BeforeAsync(Envelope envelope)
    {
        var msgType = envelope.Message?.GetType();
        var attr = msgType?.GetCustomAttributes(typeof(TransactionalAttribute), true)
                          .Cast<TransactionalAttribute>()
                          .FirstOrDefault();

        var iso = attr?.IsolationLevel ?? IsolationLevel.ReadCommitted;
        var forceOutbox = attr?.UseOutbox ?? false;

        return (iso, forceOutbox);
    }

    // ใช้ state จาก BeforeAsync
    public static async Task FinallyAsync(
        (IsolationLevel iso, bool forceOutbox) state,
        WriteDbContext writeDb,
        IOutboxCollector collector,
        IOutboxStore store,
        Envelope envelope,
        CancellationToken ct)
    {
        // ครอบ transaction เฉพาะ WriteDb
        await using var tx = await writeDb.Database.BeginTransactionAsync(state.iso, ct);

        try
        {
            // handler ถูกเรียกไปแล้วโดย Wolverine
            // ตอนนี้ค่อย save + outbox + commit
            await writeDb.SaveChangesAsync(ct);

            var pending = collector.DequeueAll();
            if (pending.Count > 0)
            {
                var selected = state.forceOutbox
                    ? pending
                    : pending.Where(x => x is IOutboxMessage).ToList();

                if (selected.Count > 0)
                {
                    var envs = selected.Select(e => new OutboxEnvelope(
                        Id: Guid.NewGuid(),
                        OccurredAt: DateTimeOffset.UtcNow,
                        Type: e.GetType().FullName ?? e.GetType().Name,
                        Payload: JsonSerializer.Serialize(e),
                        CorrelationId: envelope.CorrelationId,
                        TenantId: envelope.Headers.TryGetValue("tenant-id", out var t) ? t : null
                    )).ToList();

                    await store.EnqueueAsync(envs, ct);
                }
            }

            await writeDb.SaveChangesAsync(ct); // สำหรับ EF store (same db) จะยังอยู่ใน tx เดียวกัน
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}