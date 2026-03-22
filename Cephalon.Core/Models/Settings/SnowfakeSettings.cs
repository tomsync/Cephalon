namespace Cephalon.Core.Models.Settings;

public sealed class SnowfakeSettings
{
    public const string SectionName = "Snowfake";

    public int? DatacenterId { get; set; }
    public int? WorkerId { get; set; }
    public int? WorkerCapacity { get; set; }
    public DateTimeOffset? CustomEpoch { get; set; }
    public int ClockRegressionToleranceMilliseconds { get; set; }
}
