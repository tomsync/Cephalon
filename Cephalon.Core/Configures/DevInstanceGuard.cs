using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace Cephalon.Core.Configures;

public static class DevInstanceGuard
{
    public static void TryTerminatePreviousInstances(string? environmentName = null)
    {
        var enabled = string.Equals(
            Environment.GetEnvironmentVariable("FORCE_KILL_PREVIOUS_INSTANCE"),
            "true",
            StringComparison.OrdinalIgnoreCase);

        var resolvedEnvironmentName = string.IsNullOrWhiteSpace(environmentName)
            ? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            : environmentName;

        var isLocalDevelopmentEnvironment =
            string.Equals(resolvedEnvironmentName, "Development", StringComparison.OrdinalIgnoreCase)
            || string.Equals(resolvedEnvironmentName, "Local", StringComparison.OrdinalIgnoreCase);

        if (!enabled || !isLocalDevelopmentEnvironment)
            return;

        using var current = Process.GetCurrentProcess();
        var currentPath = TryGetProcessPath(current);

        foreach (var process in Process.GetProcessesByName(current.ProcessName))
        {
            using (process)
            {
                if (process.Id == current.Id)
                    continue;

                var otherPath = TryGetProcessPath(process);
                if (currentPath is not null &&
                    otherPath is not null &&
                    !string.Equals(currentPath, otherPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
                catch
                {
                    // Best-effort cleanup for stale dev instances.
                }
            }
        }
    }

    private static string? TryGetProcessPath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }
}
