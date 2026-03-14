using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Policy;

/// <summary>
/// Provides constants for different caching policies.
/// </summary>
public static class PolicyOutputCacheDefualt
{
    /// <summary>
    /// Represents a caching policy for posts.
    /// </summary>
    public const string CachePost = "CachePost";

    /// <summary>
    /// Represents a no-cache policy.
    /// </summary>
    public const string NoCache = "NoCache";

    /// <summary>
    /// Represents a no-lock policy.
    /// </summary>
    public const string NoLock = "NoLock";
}