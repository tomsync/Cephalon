using Cephalon.Core.Models.Settings;
using Cephalon.Core.Utilities;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupCors
{
    public static void AddCorsServices(this WebApplicationBuilder builder)
    {
        var corsSettings = builder.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>();
        if (corsSettings is null || !corsSettings.Enabled || corsSettings.AllowedOrigins.Length == 0)
            return;

        var originPredicate = CorsOriginMatcher.BuildPredicate(corsSettings.AllowedOrigins);

        builder.Services.AddCors(options =>
        {
            options.AddPolicy(CorsSettings.DefaultPolicyName, policy =>
            {
                policy.SetIsOriginAllowed(originPredicate);

                if (corsSettings.AllowAnyMethod || corsSettings.AllowedMethods.Length == 0)
                    policy.AllowAnyMethod();
                else
                    policy.WithMethods(corsSettings.AllowedMethods);

                if (corsSettings.AllowAnyHeader || corsSettings.AllowedHeaders.Length == 0)
                    policy.AllowAnyHeader();
                else
                    policy.WithHeaders(corsSettings.AllowedHeaders);

                if (corsSettings.AllowCredentials)
                    policy.AllowCredentials();

                if (corsSettings.ExposedHeaders.Length > 0)
                    policy.WithExposedHeaders(corsSettings.ExposedHeaders);

                if (corsSettings.PreflightMaxAgeSeconds > 0)
                    policy.SetPreflightMaxAge(TimeSpan.FromSeconds(corsSettings.PreflightMaxAgeSeconds));
            });
        });
    }

    public static void UseConfiguredCors(this WebApplication app)
    {
        var corsSettings = app.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>();
        if (corsSettings is null || !corsSettings.Enabled || corsSettings.AllowedOrigins.Length == 0)
            return;

        app.UseCors(CorsSettings.DefaultPolicyName);
    }
}
