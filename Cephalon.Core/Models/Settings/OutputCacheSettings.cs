using Microsoft.Extensions.Caching.StackExchangeRedis;
using System.Collections.Generic;

namespace Cephalon.Core.Models.Settings;

public class OutputCachePolicyConfigure
{
    public string Name { get; set; } = "";
    public int DurationSeconds { get; set; } = 60;
    public string[]? VaryByQueryString  { get; set; }
    public string[]? VaryByHeader { get; set; }
    public string? Tag { get; set; }
    public bool VaryByRole { get; set; } = false;
}

public class OutputCacheSettings
{
    public bool Enabled { get; set; }
    public RedisCacheOptions? RedisOptions { get; set; }
    public List<OutputCachePolicyConfigure> Policies { get; set; } = new();
}
