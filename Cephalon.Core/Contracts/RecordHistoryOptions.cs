namespace Cephalon.Core.Contracts;

public sealed class RecordHistoryOptions
{
    public const string SectionName = "RecordHistory";

    public bool Enabled { get; set; } = false;
    public RecordHistoryPartitioningOptions Partitioning { get; set; } = new();
}
