namespace Cephalon.Core.Contracts;

public sealed record RecordHistoryEntry(
    Guid id,
    DateTimeOffset occurred_at,
    string action,
    string entity_name,
    string entity_type,
    string object_name,
    string record_key,
    string partition_key,
    string? tenant_id,
    string? actor_id,
    string? correlation_id,
    string? before_json,
    string? after_json,
    string? changed_columns_json);
