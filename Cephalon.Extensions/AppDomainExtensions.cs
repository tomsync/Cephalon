using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace Cephalon.Extensions;

/// <summary>
/// AppDomain Extensions
/// </summary>
public static class AppDomainExtensions
{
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
        return domain.GetAssemblies().Where(a => assemblyName.Contains(a.GetName().Name)).ToArray();
    }

    /// <summary>
    /// Determines if the application is running in design mode or as part of a migration operation.
    /// </summary>
    /// <param name="domain">The AppDomain to check</param>
    /// <returns>True if running in design mode or during migrations, otherwise false</returns>
    public static bool IsDesignMode(this AppDomain domain)
    {
        // Check friendly name for EF tools
        var friendlyName = domain.FriendlyName?.ToLowerInvariant() ?? string.Empty;
        var isEfMigration = friendlyName.Contains("ef") ||
                            friendlyName.Contains("dotnet-ef") ||
                            friendlyName.Contains("migration");

        // Check command line arguments for migration commands
        var commandLine = Environment.CommandLine.ToLowerInvariant();
        var hasMigrateCommand = commandLine.Contains("dotnet ef") ||
                                commandLine.Contains("ef migrations add") ||
                                commandLine.Contains("ef migrations remove") ||
                                commandLine.Contains("add-migration") ||
                                commandLine.Contains("update-database");


        // Check stack trace for design-time components
        var stackTrace = new StackTrace();
        var stackTraceStr = stackTrace.ToString().ToLowerInvariant();
        var onDesignTime = stackTraceStr.Contains("microsoft.entityframeworkcore.design") ||
                            stackTraceStr.Contains("entityframework.tools") ||
                            stackTraceStr.Contains("ef.design") ||
                            stackTraceStr.Contains("migrations");

        return isEfMigration || hasMigrateCommand || onDesignTime;
    }
}