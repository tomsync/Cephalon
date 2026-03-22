using Cephalon.Core.Models.Settings;
using Cephalon.Core.Utilities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupServiceAuthentication
{
    public static void AddAuthentication(this IHostApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        builder.Services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));

        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
        var resolvedJwtSettings = JwtSettingsRuntimeResolver.Resolve(jwtSettings, builder.Environment);
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            if (!string.IsNullOrWhiteSpace(resolvedJwtSettings.Authority))
            {
                options.Authority = resolvedJwtSettings.Authority;
                options.Audience = resolvedJwtSettings.Audience;
                return;
            }

            if (string.IsNullOrWhiteSpace(resolvedJwtSettings.Key))
                return;

            var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(resolvedJwtSettings.Key));

            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = resolvedJwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = resolvedJwtSettings.Audience,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = signingKey,
                ClockSkew = TimeSpan.FromMinutes(1),
                NameClaimType = ClaimTypes.NameIdentifier,
                RoleClaimType = ClaimTypes.Role
            };
        });
    }
}
