namespace Cephalon.Core.Contracts;

public sealed class RecordHistoryPartitioningOptions
{
    public bool Enabled { get; set; } = true;
    public RecordHistoryPartitioningGranularity Granularity { get; set; } = RecordHistoryPartitioningGranularity.Monthly;
    public int EnsurePastPartitions { get; set; } = 1;
    public int EnsureFuturePartitions { get; set; } = 3;
}
