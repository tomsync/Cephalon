using Microsoft.Extensions.Configuration;
using System.Reflection;

namespace Cephalon.Extensions;

/// <summary>
/// Provides methods and properties for managing application environment settings.
/// Optimized for fewer expensive reflection calls and safer, cached access to values.
/// </summary>
public static class AppEnvironment
{
    // Backing storage for environment name (cached). Volatile for thread-safety on read/write.
    private static volatile string s_environmentName = Environment.GetEnvironmentVariable(EnvironmentKey) ?? string.Empty;

    /// <summary>
    /// Gets or sets the name of the current environment.
    /// Setting to null will store an empty string.
    /// </summary>
    public static string EnvironmentName
    {
        get => s_environmentName;
        set => s_environmentName = value ?? string.Empty;
    }

    /// <summary>
    /// Initialize or refresh the environment name using the specified key.
    /// </summary>
    /// <param name="key">The environment variable key. Defaults to "ASPNETCORE_ENVIRONMENT".</param>
    public static void Init(string key = EnvironmentKey) =>
        s_environmentName = Environment.GetEnvironmentVariable(key) ?? string.Empty;

    /// <summary>
    /// Resets the environment name to the value of the default environment key.
    /// </summary>
    public static void Reset() =>
        s_environmentName = Environment.GetEnvironmentVariable(EnvironmentKey) ?? string.Empty;

    /// <summary>
    /// Gets the value of the specified environment variable.
    /// This is a direct lookup (no caching) because environment variables can change
    /// and are cheap to read. Use <see cref="Init(string)"/> to cache the primary environment name.
    /// </summary>
    public static string Get(string variable = EnvironmentKey) =>
        Environment.GetEnvironmentVariable(variable) ?? string.Empty;

    // Map of long names -> short names (case-insensitive)
    private static readonly IReadOnlyDictionary<string, string> s_envShortMap =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [Production] = ProductionShort,
            [Development] = DevelopmentShort,
            [Staging] = StagingShort,
            [Test] = TestShort,
            [Local] = LocalShort
        };

    /// <summary>
    /// Returns a short form of the environment (e.g. "Production" -> "PROD").
    /// </summary>
    public static string GetShort(string variable = EnvironmentKey)
    {
        var env = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrWhiteSpace(env))
        {
            return string.Empty;
        }

        var trimmed = env.Trim();

        // Try the known mapping first
        if (s_envShortMap.TryGetValue(trimmed, out var shortVal))
        {
            return shortVal;
        }
        return trimmed.Length <= 4 ? trimmed.ToUpperInvariant() : trimmed[..4].ToUpperInvariant();
    }

    /// <summary>
    /// Determines if the current environment is Production.
    /// </summary>
    public static bool isProduction => string.Equals(EnvironmentName, Production, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines if the current environment is Development.
    /// </summary>
    public static bool isDevelopment => string.Equals(EnvironmentName, Development, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines if the current environment is Staging.
    /// </summary>
    public static bool isStaging => string.Equals(EnvironmentName, Staging, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines if the current environment is Test.
    /// </summary>
    public static bool isTest => string.Equals(EnvironmentName, Test, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines if the current environment is Local.
    /// </summary>
    public static bool isLocal => string.Equals(EnvironmentName, Local, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the root path of the current directory.
    /// </summary>
    public static string RootPath => Environment.CurrentDirectory;

    // Cache the entry assembly evaluation once to avoid repeated expensive reflection work.
    private static readonly Lazy<Assembly?> s_entryAssembly = new(() => GetEntryAssemblyImpl(), isThreadSafe: true);

    /// <summary>
    /// Gets the assembly of the entry assembly. Cached after first resolution.
    /// </summary>
    public static Assembly? AssemblyEntry => s_entryAssembly.Value;

    /// <summary>
    /// Gets the assembly of the executing assembly.
    /// </summary>
    public static Assembly? AssemblyExecution => Assembly.GetExecutingAssembly();

    // Cache assembly name info derived from the entry assembly.
    private static readonly Lazy<AssemblyName?> s_entryAssemblyName = new(() => AssemblyEntry?.GetName(), isThreadSafe: true);

    /// <summary>
    /// Gets the assembly name of the entry assembly.
    /// </summary>
    public static AssemblyName? AssemblyName => s_entryAssemblyName.Value;

    private static readonly Lazy<string?> s_entryAssemblyNameString = new(
        () => AssemblyName?.Name,
        isThreadSafe: true);

    private static readonly Lazy<string?> s_entryAssemblyVersionString = new(
        () => AssemblyName?.Version?.ToString(),
        isThreadSafe: true);

    private static readonly Lazy<string?> s_entryAssemblyFileVersion = new(
        () => AssemblyEntry?.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version,
        isThreadSafe: true);

    private static readonly Lazy<string?> s_entryAssemblyInformationalVersion = new(
        () => AssemblyEntry?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
        isThreadSafe: true);

    /// <summary>
    /// Cached assembly name string (or resolved from provided configuration).
    /// </summary>
    public static string? AssemblyNameString => GetAssemblyNameString();

    /// <summary>
    /// Gets assembly name string. If configuration provides an override it will be used.
    /// </summary>
    public static string? GetAssemblyNameString(IConfiguration? configuration = null)
    {
        if (configuration != null)
        {
            var assemblyName = configuration["AssemblyName"];
            if (!string.IsNullOrEmpty(assemblyName))
            {
                return assemblyName;
            }
        }

        return s_entryAssemblyNameString.Value;
    }

    /// <summary>
    /// Gets the version of the entry assembly.
    /// </summary>
    public static string? Version => s_entryAssemblyVersionString.Value;

    /// <summary>
    /// Gets the file version of the entry assembly.
    /// </summary>
    public static string? GetFileVersion => s_entryAssemblyFileVersion.Value;

    /// <summary>
    /// Gets the informational version of the entry assembly.
    /// </summary>
    public static string? GetInformationalVersion => s_entryAssemblyInformationalVersion.Value;

    /// <summary>
    /// Gets the name of the calling assembly.
    /// Note: this is not cached because calling assembly can vary per-call.
    /// </summary>
    public static string CallingAssemblyName => Assembly.GetCallingAssembly()?.GetName()?.Name ?? string.Empty;

    // Environment names
    public const string Production = "Production";
    public const string Development = "Development";
    public const string Staging = "Staging";
    public const string Test = "Test";
    public const string Local = "Local";

    public const string ProductionShort = "PROD";
    public const string DevelopmentShort = "DEV";
    public const string StagingShort = "UAT";
    public const string TestShort = "TEST";
    public const string LocalShort = "LOC";

    // Environment key
    public const string EnvironmentKey = "ASPNETCORE_ENVIRONMENT";

    // ----- Private helpers -----
    private static Assembly? GetEntryAssemblyImpl()
    {
        // Fast path: typical runtime returns the entry assembly.
        var entry = Assembly.GetEntryAssembly();
        if (entry != null)
        {
            return entry;
        }

        // Fallback for design-time or unusual hosts: search for a type named "Program"
        var domain = AppDomain.CurrentDomain;
        foreach (var asm in domain.GetAssemblies())
        {
            Type[] types;
            try
            {
                types = asm.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray()!;
            }
            catch
            {
                // If any other error occurs reading types, skip this assembly.
                continue;
            }

            if (types.Any(t => string.Equals(t?.Name, "Program", StringComparison.Ordinal)))
            {
                return asm;
            }
        }

        // Last resort: return calling assembly
        return Assembly.GetCallingAssembly();
    }

    public static void SetSystemEnvironment(string key, string value)
    {
        Environment.SetEnvironmentVariable(key, value);
    }

    public static void ClearSystemEnvironment(string key)
    {
        Environment.SetEnvironmentVariable(key, null);
    }

    public static string GetSystemEnvironment(string key)
    {
        return Environment.GetEnvironmentVariable(key);
    }
    public static T GetSystemEnvironment<T>(string key)
    {
        var val = Environment.GetEnvironmentVariable(key);
        if (string.IsNullOrEmpty(val))
        {
            return default!;
        }
        return (T)Convert.ChangeType(val, typeof(T));
    }
}
