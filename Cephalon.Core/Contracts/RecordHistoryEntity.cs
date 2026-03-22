namespace Cephalon.Core.Contracts;

[ExcludeRecordHistory]
public sealed class RecordHistoryEntity
{
    public Guid id { get; set; }
    public DateTimeOffset occurred_at { get; set; }
    public string action { get; set; } = string.Empty;
    public string entity_name { get; set; } = string.Empty;
    public string entity_type { get; set; } = string.Empty;
    public string object_name { get; set; } = string.Empty;
    public string record_key { get; set; } = string.Empty;
    public string partition_key { get; set; } = string.Empty;
    public string? tenant_id { get; set; }
    public string? actor_id { get; set; }
    public string? correlation_id { get; set; }
    public string? before_json { get; set; }
    public string? after_json { get; set; }
    public string? changed_columns_json { get; set; }
}
