using System.Diagnostics;
using System.Reflection;
namespace Cephalon.Extensions;

/// <summary>
/// AppDomain Extensions
/// </summary>
public static class AppDomainExtensions
{
    private static readonly Lazy<bool> s_isDesignMode = new(ComputeIsDesignMode);

    /// <summary>
    /// Get assembly from domain by name
    /// </summary>
    /// <param name="domain">AppDomain</param>
    /// <param name="assemblyName">string</param>
    /// <returns>Assembly</returns>
    public static Assembly GetAssemblyByName(this AppDomain domain, string assemblyName)
    {
        return domain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == assemblyName);
    }

    /// <summary>
    /// Get array of assembly from string array
    /// </summary>
    /// <param name="domain">AppDomain</param>
    /// <param name="assemblyName">string[]</param>
    /// <returns>Assembly[]</returns>
    public static Assembly[] GetAssembliesByName(this AppDomain domain, string[] assemblyName)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(assemblyName);

        var names = assemblyName
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.Ordinal);

        if (names.Count == 0)
            return [];

        return domain.GetAssemblies()
            .Where(assembly => assembly.GetName().Name is string currentName && names.Contains(currentName))
            .ToArray();
    }

    /// <summary>
    /// Determines if the application is running in design mode or as part of a migration operation.
    /// </summary>
    /// <param name="domain">The AppDomain to check</param>
    /// <returns>True if running in design mode or during migrations, otherwise false</returns>
    public static bool IsDesignMode(this AppDomain domain)
    {
        ArgumentNullException.ThrowIfNull(domain);
        return s_isDesignMode.Value;
    }

    private static bool ComputeIsDesignMode()
    {
        var domain = AppDomain.CurrentDomain;
        var friendlyName = domain.FriendlyName ?? string.Empty;
        var isEfMigration = friendlyName.Contains("dotnet-ef", StringComparison.OrdinalIgnoreCase) ||
                            friendlyName.Contains("migration", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(friendlyName, "ef", StringComparison.OrdinalIgnoreCase);

        var commandLine = Environment.CommandLine;
        var hasMigrateCommand = commandLine.Contains("dotnet ef", StringComparison.OrdinalIgnoreCase) ||
                                commandLine.Contains("ef migrations add", StringComparison.OrdinalIgnoreCase) ||
                                commandLine.Contains("ef migrations remove", StringComparison.OrdinalIgnoreCase) ||
                                commandLine.Contains("add-migration", StringComparison.OrdinalIgnoreCase) ||
                                commandLine.Contains("update-database", StringComparison.OrdinalIgnoreCase);

        var stackTraceText = new StackTrace().ToString();
        var onDesignTime = stackTraceText.Contains("microsoft.entityframeworkcore.design", StringComparison.OrdinalIgnoreCase) ||
                           stackTraceText.Contains("entityframework.tools", StringComparison.OrdinalIgnoreCase) ||
                           stackTraceText.Contains("ef.design", StringComparison.OrdinalIgnoreCase) ||
                           stackTraceText.Contains("migrations", StringComparison.OrdinalIgnoreCase);

        return isEfMigration || hasMigrateCommand || onDesignTime;
    }
}
