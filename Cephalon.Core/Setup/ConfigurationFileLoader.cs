using Microsoft.Extensions.Configuration;
using System.Reflection;

namespace Cephalon.Core.Setup;

public static class ConfigurationFileLoader
{
    public static string ResolveHostEnvironmentName(
        string[]? args = null,
        string? dotnetEnvironmentName = null,
        string? aspNetCoreEnvironmentName = null,
        string fallbackEnvironmentName = "Production")
    {
        var requestedEnvironmentName = TryGetEnvironmentOverride(args);
        if (!string.IsNullOrWhiteSpace(requestedEnvironmentName))
            return requestedEnvironmentName;

        dotnetEnvironmentName ??= Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        if (!string.IsNullOrWhiteSpace(dotnetEnvironmentName))
            return dotnetEnvironmentName;

        aspNetCoreEnvironmentName ??= Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        if (!string.IsNullOrWhiteSpace(aspNetCoreEnvironmentName))
            return aspNetCoreEnvironmentName;

        return fallbackEnvironmentName;
    }

    public static string ResolveEnvironmentName(string? environmentName, string[]? args = null, string fallbackEnvironmentName = "Production")
    {
        var requestedEnvironmentName = TryGetEnvironmentOverride(args);
        if (!string.IsNullOrWhiteSpace(requestedEnvironmentName))
            return requestedEnvironmentName;

        if (!string.IsNullOrWhiteSpace(environmentName))
            return environmentName;

        return fallbackEnvironmentName;
    }

    public static IConfigurationBuilder AddCephalonConfigurationFiles(
        this IConfigurationBuilder configurationBuilder,
        string contentRootPath,
        string environmentName,
        Assembly? userSecretsAssembly,
        string[]? args = null)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        var resolvedEnvironmentName = ResolveEnvironmentName(environmentName, args, fallbackEnvironmentName: "Production");
        var configurationRoot = ResolveConfigurationRoot(contentRootPath);

        AddAppSettings(configurationBuilder, contentRootPath, resolvedEnvironmentName);

        if (configurationRoot is not null)
        {
            if (string.Equals(Path.GetFileName(configurationRoot), "Configurations", StringComparison.OrdinalIgnoreCase))
                AddModernConfigurationFiles(configurationBuilder, configurationRoot, resolvedEnvironmentName);
            else
                AddLegacyConfigurationFiles(configurationBuilder, configurationRoot, resolvedEnvironmentName);
        }

        configurationBuilder.AddEnvironmentVariables();

        if (userSecretsAssembly is not null)
            configurationBuilder.AddUserSecrets(userSecretsAssembly, optional: true);

        if (args is { Length: > 0 })
            configurationBuilder.AddCommandLine(args);

        return configurationBuilder;
    }

    private static string? TryGetEnvironmentOverride(string[]? args)
    {
        if (args is not { Length: > 0 })
            return null;

        for (var index = 0; index < args.Length; index++)
        {
            var arg = args[index];
            if (string.IsNullOrWhiteSpace(arg))
                continue;

            if (arg.StartsWith("--environment=", StringComparison.OrdinalIgnoreCase)
                || arg.StartsWith("--env=", StringComparison.OrdinalIgnoreCase))
            {
                var splitIndex = arg.IndexOf('=', StringComparison.Ordinal);
                if (splitIndex >= 0 && splitIndex < arg.Length - 1)
                    return arg[(splitIndex + 1)..];
            }

            if ((string.Equals(arg, "--environment", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(arg, "--env", StringComparison.OrdinalIgnoreCase))
                && index + 1 < args.Length
                && !string.IsNullOrWhiteSpace(args[index + 1]))
            {
                return args[index + 1];
            }
        }

        return null;
    }

    private static void AddAppSettings(
        IConfigurationBuilder configurationBuilder,
        string contentRootPath,
        string environmentName)
    {
        if (string.IsNullOrWhiteSpace(contentRootPath))
            return;

        configurationBuilder.AddJsonFile(
            Path.Combine(contentRootPath, "appsettings.json"),
            optional: true,
            reloadOnChange: true);

        configurationBuilder.AddJsonFile(
            Path.Combine(contentRootPath, $"appsettings.{environmentName}.json"),
            optional: true,
            reloadOnChange: true);
    }

    public static string? ResolveConfigurationRoot(string contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(contentRootPath))
            return null;

        var modernRoot = Path.Combine(contentRootPath, "Configurations");
        if (Directory.Exists(modernRoot))
            return modernRoot;

        var legacyRoot = Path.Combine(contentRootPath, "Configure");
        if (Directory.Exists(legacyRoot))
            return legacyRoot;

        return null;
    }

    private static void AddModernConfigurationFiles(
        IConfigurationBuilder configurationBuilder,
        string configurationRoot,
        string environmentName)
    {
        configurationBuilder.AddJsonFile(
            Path.Combine(configurationRoot, "Setting.json"),
            optional: true,
            reloadOnChange: true);

        var categoryDirectories = Directory
            .EnumerateDirectories(configurationRoot, "*", SearchOption.TopDirectoryOnly)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);

        foreach (var categoryDirectory in categoryDirectories)
        {
            foreach (var sharedFileName in new[] { "Shared.json", "Default.json" })
            {
                var sharedFile = Path.Combine(categoryDirectory, sharedFileName);
                if (File.Exists(sharedFile))
                    configurationBuilder.AddJsonFile(sharedFile, optional: true, reloadOnChange: true);
            }

            var environmentFile = Path.Combine(categoryDirectory, $"{environmentName}.json");
            if (File.Exists(environmentFile))
                configurationBuilder.AddJsonFile(environmentFile, optional: true, reloadOnChange: true);
        }
    }

    private static void AddLegacyConfigurationFiles(
        IConfigurationBuilder configurationBuilder,
        string configurationRoot,
        string environmentName)
    {
        var jsonFiles = Directory.EnumerateFiles(configurationRoot, "*.json", SearchOption.AllDirectories);

        foreach (var file in jsonFiles)
        {
            var normalizedPath = file.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');

            if (normalizedPath.Contains("/Add.", StringComparison.OrdinalIgnoreCase))
            {
                configurationBuilder.AddJsonFile(file, optional: false, reloadOnChange: true);
                continue;
            }

            if (normalizedPath.Contains($"/{environmentName}.json", StringComparison.OrdinalIgnoreCase)
                || normalizedPath.Contains($"/{environmentName}/", StringComparison.OrdinalIgnoreCase))
            {
                configurationBuilder.AddJsonFile(file, optional: true, reloadOnChange: true);
            }
        }
    }
}
