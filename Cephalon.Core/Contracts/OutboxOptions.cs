namespace Cephalon.Core.Contracts;

public enum OutboxProvider
{
    EfCoreSameDb,
    EfCoreSeparateDb,
    RedisStreams,
}

public sealed class OutboxOptions
{
    public bool Enabled { get; set; } = true;
    public OutboxProvider Provider { get; set; } = OutboxProvider.EfCoreSameDb;
    public int BatchSize { get; set; } = 50;
    public int MaxConcurrentPublishes { get; set; } = 1;
    public int EmptyBatchDelayMs { get; set; } = 500;
    public int FailureDelayMs { get; set; } = 5000;
    public int DedicatedTenantRefreshDelayMs { get; set; } = 5000;
    public bool EnableProcessedMessageCleanup { get; set; } = true;
    public int ProcessedMessageRetentionHours { get; set; } = 168;
    public int CleanupIntervalMs { get; set; } = 300000;
    public int CleanupBatchSize { get; set; } = 1000;
    public int CleanupMaxBatchesPerIteration { get; set; } = 10;
    public string ConnectionStringName { get; set; } = "OutboxDb";
    public bool ThrowOnPostCommitFailure { get; set; } = false;
    public RedisOutboxOptions Redis { get; set; } = new();
}
