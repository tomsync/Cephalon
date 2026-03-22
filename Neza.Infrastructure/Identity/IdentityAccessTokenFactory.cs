using Cephalon.Core.Models.Settings;
using Cephalon.Core.Utilities;
using Cephalon.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Neza.Entity.Users;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Neza.Infrastructure.Identity;

public sealed class IdentityAccessTokenFactory : IIdentityAccessTokenFactory
{
    private readonly JwtSettings _jwtSettings;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<IdentityAccessTokenFactory> _logger;
    private static int _developmentFallbackLogged;

    public IdentityAccessTokenFactory(
        IOptions<JwtSettings> jwtOptions,
        IHostEnvironment environment,
        ILogger<IdentityAccessTokenFactory> logger)
    {
        _jwtSettings = jwtOptions.Value;
        _environment = environment;
        _logger = logger;
    }

    public IdentityAccessToken Create(User user, IEnumerable<string> roles, IEnumerable<Claim> claims)
    {
        var resolvedJwtSettings = JwtSettingsRuntimeResolver.Resolve(_jwtSettings, _environment);
        var signingKeyValue = JwtSettingsRuntimeResolver.ResolveRequiredLocalSigningKey(_jwtSettings, _environment);

        if (resolvedJwtSettings.UsesDevelopmentSigningKey && Interlocked.Exchange(ref _developmentFallbackLogged, 1) == 0)
        {
            _logger.LogWarning(
                "Jwt:Key is not configured. Using a deterministic local development signing key for local tokens because the current environment is {EnvironmentName}.",
                _environment.EnvironmentName);
        }

        var issuer = resolvedJwtSettings.Issuer;
        var audience = resolvedJwtSettings.Audience;
        var expires_at = DateTimeOffset.UtcNow.AddMinutes(Math.Max(5, _jwtSettings.AccessTokenLifetimeMinutes));
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKeyValue));
        var signingCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var tokenClaims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.id.ToString()),
            new(JwtRegisteredClaimNames.Jti, GuidGenerator.NewString("N")),
            new(ClaimTypes.NameIdentifier, user.id.ToString()),
            new(ClaimTypes.Name, user.user_name),
            new(ClaimTypes.Email, user.email),
            new("display_name", user.display_name),
            new("tenant-id", user.tenant_id.ToString())
        };

        if (user.platform_user_id.HasValue)
            tokenClaims.Add(new Claim("platform-user-id", user.platform_user_id.Value.ToString()));

        foreach (var role in roles.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            tokenClaims.Add(new Claim(ClaimTypes.Role, role));
        }

        foreach (var claim in claims)
        {
            var duplicate = tokenClaims.Any(existing => existing.Type == claim.Type && existing.Value == claim.Value);
            if (!duplicate)
                tokenClaims.Add(claim);
        }

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: tokenClaims,
            notBefore: DateTime.UtcNow,
            expires: expires_at.UtcDateTime,
            signingCredentials: signingCredentials);

        return new IdentityAccessToken(
            access_token: new JwtSecurityTokenHandler().WriteToken(token),
            token_type: "Bearer",
            expires_at: expires_at);
    }
}
