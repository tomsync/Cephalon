using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;

namespace Cephalon.Core.Infrastructures;

public sealed class EfCoreRecordHistoryStore : IRecordHistoryStore
{
    private readonly RecordHistoryDbContext _dbContext;

    public EfCoreRecordHistoryStore(RecordHistoryDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AppendAsync(IEnumerable<RecordHistoryEntry> entries, CancellationToken ct)
    {
        var items = entries.ToArray();
        if (items.Length == 0)
            return;

        _dbContext.RecordHistory.AddRange(items.Select(static entry => new RecordHistoryEntity
        {
            id = entry.id,
            occurred_at = entry.occurred_at,
            action = entry.action,
            entity_name = entry.entity_name,
            entity_type = entry.entity_type,
            object_name = entry.object_name,
            record_key = entry.record_key,
            partition_key = entry.partition_key,
            tenant_id = entry.tenant_id,
            actor_id = entry.actor_id,
            correlation_id = entry.correlation_id,
            before_json = entry.before_json,
            after_json = entry.after_json,
            changed_columns_json = entry.changed_columns_json
        }));

        await _dbContext.SaveChangesAsync(ct);
    }
}
