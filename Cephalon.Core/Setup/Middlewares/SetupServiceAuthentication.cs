using Cephalon.Core.Setup.Middlewares;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupServiceAuthentication
{
    public static void AddAuthentication(this IHostApplicationBuilder builder)
    {        
        var configuration = builder.Configuration;
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.Authority = configuration["Jwt:Authority"];
            options.Audience = configuration["Jwt:Audience"];
            // If you use a symmetric key instead of an authority, configure TokenValidationParameters here:
            // options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
            // {
            //     ValidateIssuer = true,
            //     ValidateAudience = true,
            //     ValidateLifetime = true,
            //     ValidateIssuerSigningKey = true,
            //     IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]))
            // };
        });
    }
}
