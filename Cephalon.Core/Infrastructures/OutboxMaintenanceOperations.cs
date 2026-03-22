using Cephalon.Core.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Core.Infrastructures;

internal static class OutboxMaintenanceOperations
{
    public static async Task<int> DeleteProcessedMessagesAsync(
        DbContext dbContext,
        DbSet<OutboxMessageEntity> outboxMessages,
        DateTimeOffset processedBeforeUtc,
        int maxCount,
        CancellationToken ct)
    {
        var size = Math.Max(0, maxCount);
        if (size == 0)
            return 0;

        var deleteIds = await GetDeleteIdsAsync(dbContext, outboxMessages, processedBeforeUtc, size, ct);
        if (deleteIds.Length == 0)
            return 0;

        return await outboxMessages
            .Where(x => deleteIds.Contains(x.Id))
            .ExecuteDeleteAsync(ct);
    }

    private static Task<Guid[]> GetDeleteIdsAsync(
        DbContext dbContext,
        DbSet<OutboxMessageEntity> outboxMessages,
        DateTimeOffset processedBeforeUtc,
        int maxCount,
        CancellationToken ct)
        => dbContext.Database.IsSqlite()
            ? GetDeleteIdsForSqliteAsync(outboxMessages, processedBeforeUtc, maxCount, ct)
            : outboxMessages
                .AsNoTracking()
                .Where(x => x.ProcessedAt != null && x.ProcessedAt < processedBeforeUtc)
                .OrderBy(x => x.ProcessedAt)
                .Select(x => x.Id)
                .Take(maxCount)
                .ToArrayAsync(ct);

    private static async Task<Guid[]> GetDeleteIdsForSqliteAsync(
        DbSet<OutboxMessageEntity> outboxMessages,
        DateTimeOffset processedBeforeUtc,
        int maxCount,
        CancellationToken ct)
    {
        // SQLite's EF provider still has gaps around ordering/filtering DateTimeOffset in SQL,
        // so keep the production path server-side and use a deterministic client-side fallback here.
        var candidates = await outboxMessages
            .AsNoTracking()
            .Where(x => x.ProcessedAt != null)
            .Select(x => new ProcessedOutboxMessageCandidate
            {
                Id = x.Id,
                ProcessedAt = x.ProcessedAt
            })
            .ToArrayAsync(ct);

        return candidates
            .Where(x => x.ProcessedAt.HasValue && x.ProcessedAt.Value < processedBeforeUtc)
            .OrderBy(x => x.ProcessedAt)
            .Take(maxCount)
            .Select(x => x.Id)
            .ToArray();
    }

    private sealed class ProcessedOutboxMessageCandidate
    {
        public Guid Id { get; init; }
        public DateTimeOffset? ProcessedAt { get; init; }
    }
}
