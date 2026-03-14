using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Configuration;
using Cephalon.Extensions.Models;
using Cephalon.Extensions.Models.Settings;
using Cephalon.Extensions.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Cephalon.Extensions.Services;

public static class MiddlewareRegistration
{
    // ✅ Cache discovered localizers to avoid repeated scanning
    private static List<(IStringLocalizer Localizer, int Priority, string AssemblyName)>? _cachedLocalizers;
    private static readonly object _cacheLock = new();

    public static void UseLocalizations(this IServiceProvider service)
    {
        var localizerFactory = service.GetRequiredService<IStringLocalizerFactory>();
        var localizer = localizerFactory.Create(typeof(Resources.ResourceKeys));

        var localizationService = service.GetService<ILocalizationService>();
        if (localizationService == null)
        {
            return;
        }

        // Configure HttpStatusCodeHelper to use ILocalizationService (priority-based)
        HttpStatusCodeHelper.ConfigureLocalizationService(localizationService);

        // Get localization settings from configuration
        var configuration = service.GetService<IConfiguration>();
        var settings = configuration?
            .GetSection(LocalizationSettings.SectionName)
            .Get<LocalizationSettings>() ?? new LocalizationSettings();

        // ✅ Use cached localizers if available
        List<(IStringLocalizer Localizer, int Priority, string AssemblyName)> discoveredLocalizers;
        
        lock (_cacheLock)
        {
            if (_cachedLocalizers == null)
            {
                // First time: discover and cache
                _cachedLocalizers = DiscoverResourceLocalizers(localizerFactory, settings);
                System.Diagnostics.Debug.WriteLine(
                    $"[Localization] Cached {_cachedLocalizers.Count} resource localizers");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[Localization] Using cached localizers ({_cachedLocalizers.Count} found)");
            }
            
            discoveredLocalizers = _cachedLocalizers;
        }
        
        foreach (var (resourceLocalizer, priority, assemblyName) in discoveredLocalizers)
        {
            try
            {
                localizationService.RegisterLocalizer(resourceLocalizer, priority);
                
                System.Diagnostics.Debug.WriteLine(
                    $"[Localization] Registered: {assemblyName} with priority {priority}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[Localization] Failed to register {assemblyName}: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Clears the cached localizers. Useful for testing or when resources are updated at runtime.
    /// </summary>
    public static void ClearLocalizationCache()
    {
        lock (_cacheLock)
        {
            _cachedLocalizers = null;
            System.Diagnostics.Debug.WriteLine("[Localization] Cache cleared");
        }
    }

    /// <summary>
    /// Discovers all resource localizers from loaded assemblies and assigns priority based on dependency hierarchy.
    /// Top-level projects (like entry assembly) get highest priority.
    /// </summary>
    private static List<(IStringLocalizer Localizer, int Priority, string AssemblyName)> DiscoverResourceLocalizers(
        IStringLocalizerFactory localizerFactory,
        LocalizationSettings settings)
    {
        var results = new List<(IStringLocalizer Localizer, int Priority, string AssemblyName)>();
        
        if (!settings.AutoDiscovery)
        {
            System.Diagnostics.Debug.WriteLine("[Localization] Auto-discovery disabled");
            return results;
        }

        var entryAssembly = Assembly.GetEntryAssembly();
        var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Where(a => ShouldIncludeAssembly(a, settings))
            .Where(a => HasEmbeddedResources(a))
            .ToList();

        System.Diagnostics.Debug.WriteLine(
            $"[Localization] Scanning {loadedAssemblies.Count} assemblies for resources");

        // Log assembly names for debugging
        foreach (var asm in loadedAssemblies)
        {
            System.Diagnostics.Debug.WriteLine($"  - {asm.GetName().Name}");
        }

        // Build dependency map to calculate priority
        var dependencyDepths = CalculateDependencyDepths(loadedAssemblies, entryAssembly);

        foreach (var assembly in loadedAssemblies)
        {
            var assemblyName = assembly.GetName().Name;
            if (string.IsNullOrEmpty(assemblyName))
            {
                continue;
            }

            // ค้นหา resource files ทั้งหมดจาก assembly's embedded resources
            var resourcePatterns = DiscoverResourcePatternsFromAssembly(assembly);

            foreach (var pattern in resourcePatterns)
            {
                try
                {
                    var resourceLocalizer = localizerFactory.Create(pattern, assemblyName);
                    
                    // ทดสอบว่า resource มีอยู่จริงหรือไม่โดยพยายามดึง key ตัวอย่าง
                    // ถ้าทุก key ไม่พบ แสดงว่า resource file ไม่มีจริง
                    var testKeys = new[] { "Response_401_Title", "Error", "Success", "test" };
                    var hasAnyResource = testKeys.Any(k => !resourceLocalizer[k].ResourceNotFound);

                    if (hasAnyResource)
                    {
                        // คำนวณ priority จาก dependency depth
                        // โปรเจคที่ใกล้ entry assembly มากที่สุดได้ priority สูงสุด
                        var priority = dependencyDepths.GetValueOrDefault(assemblyName, 0);
                        
                        results.Add((resourceLocalizer, priority, $"{assemblyName}.{pattern}"));
                        
                        // ไม่ break เพื่อให้สามารถ register resource หลายไฟล์จาก assembly เดียวกันได้
                        // เช่น Resources.Translate และ Resources.Errors
                    }
                }
                catch
                {
                    // Resource pattern ไม่พบ - ข้ามไป
                }
            }
        }

        // เรียงตาม priority จากมากไปน้อย
        return results.OrderByDescending(r => r.Priority).ToList();
    }

    /// <summary>
    /// Checks if an assembly contains any embedded .resources files.
    /// This helps filter out assemblies without localization resources early.
    /// </summary>
    private static bool HasEmbeddedResources(Assembly assembly)
    {
        try
        {
            var resourceNames = assembly.GetManifestResourceNames();
            var hasResources = resourceNames.Any(r => r.EndsWith(".resources", StringComparison.OrdinalIgnoreCase));
            
            if (!hasResources)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[Localization] Skipped assembly (no resources): {assembly.GetName().Name}");
            }
            
            return hasResources;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Determines whether an assembly should be included in resource discovery based on settings.
    /// </summary>
    private static bool ShouldIncludeAssembly(Assembly assembly, LocalizationSettings settings)
    {
        var assemblyName = assembly.GetName().Name;
        if (string.IsNullOrEmpty(assemblyName))
        {
            return false;
        }

        // Filter out system assemblies if not explicitly included
        if (!settings.IncludeSystemAssemblies)
        {
            if (IsSystemAssembly(assemblyName))
            {
                return false;
            }
        }

        // Check exclusion patterns first (takes precedence)
        if (settings.ExcludeAssemblies != null && settings.ExcludeAssemblies.Any())
        {
            if (settings.ExcludeAssemblies.Any(pattern => MatchesPattern(assemblyName, pattern)))
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[Localization] Excluded assembly: {assemblyName}");
                return false;
            }
        }

        // Check inclusion patterns
        if (settings.IncludeAssemblies != null && settings.IncludeAssemblies.Any())
        {
            var included = settings.IncludeAssemblies.Any(pattern => MatchesPattern(assemblyName, pattern));
            if (!included)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[Localization] Skipped assembly (not in include list): {assemblyName}");
            }
            return included;
        }

        // If no inclusion patterns specified, include by default
        return true;
    }

    /// <summary>
    /// Checks if an assembly name is a system assembly.
    /// </summary>
    private static bool IsSystemAssembly(string assemblyName)
    {
        // เพิ่ม common assemblies ที่ไม่มี resources
        var systemPrefixes = new[]
        {
            "System.",
            "Microsoft.",
            "netstandard",
            "mscorlib",
            "Windows.",
            "Mono.",
            "NuGet.",
            "Newtonsoft.",
            "Swashbuckle.",
            "Scalar.",
            "AutoMapper",
            "FluentValidation",
            "Serilog",
            "MediatR",
            "EntityFramework",
            "Dapper",
            "xunit",
            "nunit",
            "testhost",
            "vstest",
            "coverlet",
            "Azure.",
            "AWSSDK.",
            "Google.",
            "Polly",
            "StackExchange.Redis",
            "RabbitMQ",
            "Confluent.Kafka"
        };

        return systemPrefixes.Any(prefix => 
            assemblyName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            assemblyName.Equals(prefix.TrimEnd('.'), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Matches an assembly name against a pattern (supports wildcards).
    /// </summary>
    private static bool MatchesPattern(string assemblyName, string pattern)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            return false;
        }

        // Escape special regex characters except *
        var regexPattern = "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$";
        
        return Regex.IsMatch(assemblyName, regexPattern, RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// Discovers resource patterns from assembly's embedded resources.
    /// Looks for .resources files that match "Resources.*" pattern.
    /// </summary>
    private static HashSet<string> DiscoverResourcePatternsFromAssembly(Assembly assembly)
    {
        var patterns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        try
        {
            // Get all embedded resource names from the assembly
            var resourceNames = assembly.GetManifestResourceNames();
            
            foreach (var resourceName in resourceNames)
            {
                // ค้นหา .resources files (compiled resx files)
                // รูปแบบ: "AssemblyName.Resources.FileName.resources"
                // หรือ: "AssemblyName.Folder.Resources.FileName.resources"
                if (resourceName.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
                {
                    // แยกชื่อออกมา เช่น "Neza.Api.Resources.Translate.resources"
                    var parts = resourceName.Split('.');
                    
                    // หา "Resources" ในชื่อ
                    var resourcesIndex = Array.FindIndex(parts, p => 
                        string.Equals(p, "Resources", StringComparison.OrdinalIgnoreCase));
                    
                    if (resourcesIndex >= 0 && resourcesIndex < parts.Length - 2)
                    {
                        // สร้าง pattern จาก "Resources" ไปจนถึงชื่อไฟล์ (ไม่รวม .resources)
                        // เช่น: "Resources.Translate"
                        var patternParts = parts.Skip(resourcesIndex)
                            .Take(parts.Length - resourcesIndex - 1); // ตัดท้าย ".resources"
                        
                        var pattern = string.Join(".", patternParts);
                        
                        if (!string.IsNullOrEmpty(pattern))
                        {
                            patterns.Add(pattern);
                        }
                    }
                    else if (parts.Length >= 2)
                    {
                        // Fallback: ใช้ชื่อไฟล์โดยตรง (ไม่มี "Resources" prefix)
                        // เช่น "Translate" จาก "Neza.Api.Translate.resources"
                        var fileName = parts[parts.Length - 2]; // ตัดท้าย ".resources"
                        if (!string.IsNullOrEmpty(fileName))
                        {
                            patterns.Add(fileName);
                        }
                    }
                }
            }
        }
        catch
        {
            // Silently fail if unable to read manifest resources
        }
        
        return patterns;
    }

    /// <summary>
    /// Calculate dependency depth for each assembly.
    /// Entry assembly = highest depth (1000), direct dependencies = 900, their dependencies = 800, etc.
    /// </summary>
    private static Dictionary<string, int> CalculateDependencyDepths(
        List<Assembly> assemblies,
        Assembly? entryAssembly)
    {
        var depths = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        
        if (entryAssembly != null)
        {
            var entryName = entryAssembly.GetName().Name;
            if (!string.IsNullOrEmpty(entryName))
            {
                // Entry assembly ได้ priority สูงสุด
                depths[entryName] = 1000;
                
                // คำนวณ depth ของ dependencies
                CalculateDepthRecursive(entryAssembly, assemblies, depths, 900);
            }
        }

        // Assemblies ที่ไม่มีใน dependency tree จะได้ depth = 0
        return depths;
    }

    private static void CalculateDepthRecursive(
        Assembly assembly,
        List<Assembly> allAssemblies,
        Dictionary<string, int> depths,
        int currentDepth)
    {
        if (currentDepth <= 0)
        {
            return; // ป้องกัน infinite loop
        }

        var referencedNames = assembly.GetReferencedAssemblies()
            .Select(an => an.Name)
            .Where(n => !string.IsNullOrEmpty(n))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var refName in referencedNames)
        {
            // อัปเดต depth ถ้ายังไม่มี หรือ depth ใหม่สูงกว่า
            if (!depths.ContainsKey(refName!) || depths[refName!] < currentDepth)
            {
                depths[refName!] = currentDepth;

                // หา assembly ที่ตรงกับชื่อนี้และคำนวณ dependencies ของมันต่อ
                var referencedAssembly = allAssemblies
                    .FirstOrDefault(a => string.Equals(
                        a.GetName().Name, 
                        refName, 
                        StringComparison.OrdinalIgnoreCase));

                if (referencedAssembly != null)
                {
                    CalculateDepthRecursive(
                        referencedAssembly, 
                        allAssemblies, 
                        depths, 
                        currentDepth - 100);
                }
            }
        }
    }
}