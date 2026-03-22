using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cephalon.Core.Infrastructures;

internal sealed class EfCoreOutboxBatchLease : IOutboxBatchLease
{
    private readonly DbContext _dbContext;
    private readonly IDbContextTransaction _transaction;
    private readonly Dictionary<Guid, OutboxMessageEntity> _rowsById;
    private bool _isCompleted;

    public EfCoreOutboxBatchLease(
        DbContext dbContext,
        IDbContextTransaction transaction,
        IReadOnlyList<OutboxMessageEntity> rows)
    {
        _dbContext = dbContext;
        _transaction = transaction;
        _rowsById = rows.ToDictionary(x => x.Id);
        Messages = rows
            .Select(x => new OutboxEnvelope(x.Id, x.OccurredAt, x.Type, x.Payload, x.CorrelationId, x.TenantId))
            .ToArray();
    }

    public IReadOnlyList<OutboxEnvelope> Messages { get; }

    public async Task CompleteAsync(IEnumerable<OutboxEnvelope> processed, IEnumerable<OutboxFailure> failed, CancellationToken ct)
    {
        var processedIds = processed.Select(x => x.Id).ToHashSet();
        var failures = failed.ToDictionary(x => x.Envelope.Id, x => x.Error);
        var processedAt = DateTimeOffset.UtcNow;

        foreach (var (id, row) in _rowsById)
        {
            if (processedIds.Contains(id))
            {
                row.ProcessedAt = processedAt;
                row.Error = null;
                continue;
            }

            if (failures.TryGetValue(id, out var error))
                row.Error = error;
        }

        await _dbContext.SaveChangesAsync(ct);
        await _transaction.CommitAsync(ct);
        _isCompleted = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (!_isCompleted)
            await _transaction.RollbackAsync();

        await _transaction.DisposeAsync();
    }
}

internal sealed class StoreBackedOutboxBatchLease : IOutboxBatchLease
{
    public static StoreBackedOutboxBatchLease Empty { get; } = new(Array.Empty<OutboxEnvelope>(), null);

    private readonly IOutboxStore? _store;

    public StoreBackedOutboxBatchLease(IReadOnlyList<OutboxEnvelope> messages, IOutboxStore? store)
    {
        Messages = messages;
        _store = store;
    }

    public IReadOnlyList<OutboxEnvelope> Messages { get; }

    public async Task CompleteAsync(IEnumerable<OutboxEnvelope> processed, IEnumerable<OutboxFailure> failed, CancellationToken ct)
    {
        if (_store is null)
            return;

        var processedBatch = processed as IReadOnlyList<OutboxEnvelope> ?? processed.ToArray();
        if (processedBatch.Count > 0)
            await _store.MarkProcessedAsync(processedBatch, ct);

        var failedBatch = failed as IReadOnlyList<OutboxFailure> ?? failed.ToArray();
        if (failedBatch.Count > 0)
            await _store.MarkFailedAsync(failedBatch, ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal static class EfCoreOutboxLeaseFactory
{
    public static async Task<IOutboxBatchLease> CreateAsync(
        DbContext dbContext,
        DbSet<OutboxMessageEntity> outbox,
        IOutboxStore fallbackStore,
        int take,
        CancellationToken ct)
    {
        var size = Math.Max(0, take);
        if (size == 0 || !dbContext.Database.IsNpgsql())
        {
            var messages = size == 0
                ? Array.Empty<OutboxEnvelope>()
                : await fallbackStore.DequeueBatchAsync(size, ct);
            return messages.Count == 0
                ? StoreBackedOutboxBatchLease.Empty
                : new StoreBackedOutboxBatchLease(messages, fallbackStore);
        }

        var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        try
        {
            var leaseSql = BuildLeaseSql(dbContext, size);
            var rows = await Microsoft.EntityFrameworkCore.RelationalQueryableExtensions
                .FromSqlRaw(outbox, leaseSql)
                .ToListAsync(ct);
            if (rows.Count == 0)
            {
                await transaction.CommitAsync(ct);
                await transaction.DisposeAsync();
                return StoreBackedOutboxBatchLease.Empty;
            }

            return new EfCoreOutboxBatchLease(dbContext, transaction, rows);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            await transaction.DisposeAsync();
            throw;
        }
    }

    private static string BuildLeaseSql(DbContext dbContext, int take)
    {
        var entityType = dbContext.Model.FindEntityType(typeof(OutboxMessageEntity))
            ?? throw new InvalidOperationException("OutboxMessageEntity is not part of the current model.");

        var tableName = entityType.GetTableName()
            ?? throw new InvalidOperationException("Outbox table name is not configured.");

        var storeObject = StoreObjectIdentifier.Table(tableName, entityType.GetSchema());
        var occurredAtColumn = QuoteIdentifier(GetColumnName(entityType, nameof(OutboxMessageEntity.OccurredAt), storeObject));
        var processedAtColumn = QuoteIdentifier(GetColumnName(entityType, nameof(OutboxMessageEntity.ProcessedAt), storeObject));
        var table = QuoteTable(entityType.GetSchema(), tableName);

        return $"SELECT * FROM {table} WHERE {processedAtColumn} IS NULL ORDER BY {occurredAtColumn} LIMIT {take} FOR UPDATE SKIP LOCKED";
    }

    private static string GetColumnName(IReadOnlyEntityType entityType, string propertyName, StoreObjectIdentifier storeObject)
    {
        return entityType.FindProperty(propertyName)?.GetColumnName(storeObject)
            ?? throw new InvalidOperationException($"Column mapping for '{propertyName}' is not configured.");
    }

    private static string QuoteTable(string? schema, string tableName)
        => string.IsNullOrWhiteSpace(schema)
            ? QuoteIdentifier(tableName)
            : $"{QuoteIdentifier(schema)}.{QuoteIdentifier(tableName)}";

    private static string QuoteIdentifier(string value)
        => "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
