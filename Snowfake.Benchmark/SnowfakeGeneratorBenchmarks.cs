using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using Snowfake.ix;
using Snowfake.ix.Abstractions;

namespace Snowfake.Benchmark;

[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.HostProcess)]
public class SnowfakeGeneratorBenchmarks
{
    private readonly SfidGenerator _generator = new(
        new SfidOptions
        {
            DatacenterId = 1,
            WorkerId = 1,
        });

    [Benchmark(Baseline = true)]
    public long NextId()
        => _generator.NextId();

    [Benchmark]
    public OrderId NextTypedId()
        => _generator.Next<OrderId>();

    public readonly record struct OrderId(long Value) : ISfid<OrderId>
    {
        public static OrderId FromInt64(long value)
            => new(value);
    }
}
