using Microsoft.Extensions.Hosting;
using System.Globalization;
using System.Text;

namespace Cephalon.Core.Infrastructures;

internal static class ApplicationInstanceResolver
{
    public static string ResolveApplicationName(IHostEnvironment environment)
    {
        var raw = environment.ApplicationName;
        if (string.IsNullOrWhiteSpace(raw))
            return "app";

        var simpleName = raw.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        return Sanitize(string.IsNullOrWhiteSpace(simpleName) ? raw : simpleName);
    }

    public static string ResolveInstanceId(string? configuredInstanceId, string applicationName)
    {
        if (!string.IsNullOrWhiteSpace(configuredInstanceId))
            return Sanitize(configuredInstanceId);

        var hostIdentity =
            Environment.GetEnvironmentVariable("POD_NAME") ??
            Environment.GetEnvironmentVariable("CONTAINER_APP_REPLICA_NAME") ??
            Environment.GetEnvironmentVariable("WEBSITE_INSTANCE_ID") ??
            Environment.GetEnvironmentVariable("HOSTNAME") ??
            Environment.GetEnvironmentVariable("COMPUTERNAME") ??
            Environment.MachineName;

        return $"{applicationName}-{Sanitize(hostIdentity)}-{Environment.ProcessId.ToString(CultureInfo.InvariantCulture)}";
    }

    private static string Sanitize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "instance";

        var builder = new StringBuilder(value.Length);
        foreach (var ch in value.Trim())
        {
            builder.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '-');
        }

        var sanitized = builder.ToString().Trim('-');
        return string.IsNullOrWhiteSpace(sanitized) ? "instance" : sanitized;
    }
}
