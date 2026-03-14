using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Extensions.Models.Settings;

/// <summary>
/// Configuration settings for localization resource discovery.
/// </summary>
public class LocalizationSettings
{
    public const string SectionName = "Localization";

    /// <summary>
    /// List of assembly name patterns to include in resource discovery.
    /// Supports wildcards (*). If empty or null, all assemblies are scanned.
    /// </summary>
    /// <example>["Neza.*", "Cephalon.*", "MyApp"]</example>
    public List<string>? IncludeAssemblies { get; set; }

    /// <summary>
    /// List of assembly name patterns to exclude from resource discovery.
    /// Supports wildcards (*). Takes precedence over IncludeAssemblies.
    /// </summary>
    /// <example>["System.*", "Microsoft.*"]</example>
    public List<string>? ExcludeAssemblies { get; set; }

    /// <summary>
    /// Whether to enable automatic resource discovery.
    /// Default is true.
    /// </summary>
    public bool AutoDiscovery { get; set; } = true;

    /// <summary>
    /// Whether to include system assemblies in discovery.
    /// Default is false.
    /// </summary>
    public bool IncludeSystemAssemblies { get; set; } = false;
}
