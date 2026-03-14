using System;

namespace Cephalon.Core.Contracts;

public enum OutboxProvider { EfCoreSameDb, EfCoreSeparateDb, RedisStreams }

public sealed class OutboxOptions
{
    public bool Enabled { get; set; } = true;
    public OutboxProvider Provider { get; set; } = OutboxProvider.EfCoreSameDb;
    public int BatchSize { get; set; } = 50;
    public int EmptyBatchDelayMs { get; set; } = 500; // 0 = no delay
}