using Cephalon.Core.Models.Settings;
using Cephalon.Extensions;
using Microsoft.Extensions.Hosting;
using System.Security.Cryptography;
using System.Text;

namespace Cephalon.Core.Utilities;

public static class JwtSettingsRuntimeResolver
{
    public static ResolvedJwtSettings Resolve(JwtSettings? settings, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        settings ??= new JwtSettings();

        var issuer = string.IsNullOrWhiteSpace(settings.Issuer)
            ? "neza-api"
            : settings.Issuer;
        var audience = string.IsNullOrWhiteSpace(settings.Audience)
            ? issuer
            : settings.Audience;
        var authority = string.IsNullOrWhiteSpace(settings.Authority)
            ? null
            : settings.Authority;
        var key = string.IsNullOrWhiteSpace(settings.Key)
            ? null
            : settings.Key;

        if (!string.IsNullOrWhiteSpace(key))
            return new ResolvedJwtSettings(authority, issuer, audience, key, UsesDevelopmentSigningKey: false);

        if (!IsLocalDevelopmentEnvironment(environment))
            return new ResolvedJwtSettings(authority, issuer, audience, Key: null, UsesDevelopmentSigningKey: false);

        return new ResolvedJwtSettings(
            authority,
            issuer,
            audience,
            BuildDevelopmentSigningKey(environment, issuer, audience),
            UsesDevelopmentSigningKey: true);
    }

    public static string ResolveRequiredLocalSigningKey(JwtSettings? settings, IHostEnvironment environment)
    {
        var resolved = Resolve(settings, environment);
        if (!string.IsNullOrWhiteSpace(resolved.Key))
            return resolved.Key;

        throw new InvalidOperationException(
            "Jwt:Key is required to issue local access tokens outside Development or Local. Configure it via user secrets, environment variables, or your platform secret manager.");
    }

    private static bool IsLocalDevelopmentEnvironment(IHostEnvironment environment)
        => environment.IsDevelopment()
            || string.Equals(environment.EnvironmentName, AppEnvironment.Local, StringComparison.OrdinalIgnoreCase);

    private static string BuildDevelopmentSigningKey(IHostEnvironment environment, string issuer, string audience)
    {
        var seed = string.Join(
            "|",
            "cephalon-development-jwt-signing-key",
            environment.ApplicationName ?? "cephalon-app",
            environment.EnvironmentName ?? "Development",
            issuer,
            audience);

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        return "dev-" + Convert.ToHexString(hash);
    }
}

public readonly record struct ResolvedJwtSettings(
    string? Authority,
    string Issuer,
    string Audience,
    string? Key,
    bool UsesDevelopmentSigningKey);
