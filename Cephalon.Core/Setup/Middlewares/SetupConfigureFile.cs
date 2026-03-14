using Cephalon.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupConfigureFile
{
    public static void AddConfigureFiles(this WebApplicationBuilder builder, string[] args)
    {        
        var entryAssembly = Assembly.GetEntryAssembly();
        if (entryAssembly == null)
        {
            // Nothing further we can do if entry assembly is unavailable
            builder.Configuration.AddEnvironmentVariables().AddUserSecrets(entryAssembly).AddCommandLine(args);
            return;
        }

        string basePath = Path.GetDirectoryName(entryAssembly.Location) ?? string.Empty;
        string configPath = Path.Combine(basePath, "Configure");
        if (!Directory.Exists(configPath))
        {
            builder.Configuration.AddEnvironmentVariables().AddUserSecrets(entryAssembly).AddCommandLine(args);
            return;
        }

        // Use EnumerateFiles to avoid allocating a large array for many files
        IEnumerable<string> fileEnum;
        try
        {
            fileEnum = Directory.EnumerateFiles(configPath, "*", SearchOption.AllDirectories);
        }
        catch
        {
            builder.Configuration.AddEnvironmentVariables().AddUserSecrets(entryAssembly).AddCommandLine(args);
            return;
        }

        string[] reloadFiles = builder.Configuration.GetSection("ReloadConfigFiles").Get<string[]>() ?? Array.Empty<string>();

        // Pre-normalize reload file patterns to '/' separators for fast checks
        for (int i = 0; i < reloadFiles.Length; i++)
        {
            if (!string.IsNullOrEmpty(reloadFiles[i]))
            {
                reloadFiles[i] = reloadFiles[i].Replace('\\', '/');
            }
        }

        var logProviders = builder.Configuration.GetSection("LogProvider")?.Get<string[]>() ?? Array.Empty<string>();

        // Precompute logger target segments for fast matching
        var loggerTargets = new List<string>(logProviders.Length);
        foreach (var lp in logProviders)
        {
            if (!string.IsNullOrEmpty(lp))
            {
                loggerTargets.Add($"/{lp}/{AppEnvironment.EnvironmentName}");
            }
        }

        foreach (var file in fileEnum)
        {
            if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Normalize separators once per file to reduce repeated allocations
            string cogfile = file.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');

            bool reload = false;
            for (int i = 0; i < reloadFiles.Length; i++)
            {
                var rf = reloadFiles[i];
                if (!string.IsNullOrEmpty(rf) && cogfile.IndexOf(rf, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    reload = true;
                    break;
                }
            }

            if (cogfile.IndexOf("/Add.", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                builder.Configuration.AddJsonFile(cogfile, optional: false, reloadOnChange: reload);
            }
            else if (cogfile.IndexOf("/Logger/", StringComparison.OrdinalIgnoreCase) >= 0 && loggerTargets.Count > 0)
            {
                // Match any of the precomputed logger segments
                for (int i = 0; i < loggerTargets.Count; i++)
                {
                    if (cogfile.IndexOf(loggerTargets[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        builder.Configuration.AddJsonFile(cogfile, optional: false, reloadOnChange: reload);
                        break;
                    }
                }
            }
            else if (cogfile.IndexOf(AppEnvironment.EnvironmentName, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Environment-specific default: optional true
                builder.Configuration.AddJsonFile(cogfile, optional: true, reloadOnChange: reload);
            }
        }

        builder.Configuration.AddEnvironmentVariables().AddUserSecrets(entryAssembly).AddCommandLine(args);
    }
}
