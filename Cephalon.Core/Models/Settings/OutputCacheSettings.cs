namespace Cephalon.Core.Models.Settings;

public enum CacheProvider
{
    Memory,
    Redis,
}

public sealed class DistributedCacheSettings
{
    public const string SectionName = "DistributedCache";

    public bool Enabled { get; set; } = false;
    public CacheProvider Provider { get; set; } = CacheProvider.Memory;
    public string InstanceName { get; set; } = "cephalon:";
}

public class OutputCachePolicyConfigure
{
    public string Name { get; set; } = "";
    public int DurationSeconds { get; set; } = 60;
    public string[]? VaryByQueryString { get; set; }
    public string[]? VaryByHeader { get; set; }
    public string? Tag { get; set; }
    public bool VaryByRole { get; set; } = false;
}

public class OutputCacheSettings
{
    public bool Enabled { get; set; }
    public CacheProvider Provider { get; set; } = CacheProvider.Memory;
    public string InstanceName { get; set; } = "output-cache";
    public List<OutputCachePolicyConfigure> Policies { get; set; } = new();
}
