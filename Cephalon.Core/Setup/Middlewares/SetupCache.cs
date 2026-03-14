using Cephalon.Core.Models.Settings;
using Cephalon.Core.Policy;
using Cephalon.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Security.Claims;
using System.Text;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupCache
{
    public static void AddCacheServices(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddConfiguredOutputCache(builder.Configuration);

        var responseCachingEnabled = builder.Configuration.GetValue("ResponseCacheOptions:Enabled", true);
        if (!responseCachingEnabled)
            return;

        builder.Services.AddResponseCaching(options =>
        {
            options.UseCaseSensitivePaths = builder.Configuration.GetValue("ResponseCacheOptions:UseCaseSensitivePaths", false);

            var maximumBodySizeBytes = builder.Configuration.GetValue("ResponseCacheOptions:MaximumBodySizeBytes", 5L * 1024 * 1024);
            if (maximumBodySizeBytes > 0)
                options.MaximumBodySize = maximumBodySizeBytes;

            var sizeLimitBytes = builder.Configuration.GetValue("ResponseCacheOptions:SizeLimitBytes", 50L * 1024 * 1024);
            if (sizeLimitBytes > 0)
                options.SizeLimit = sizeLimitBytes;
        });
    }

    private static IServiceCollection AddConfiguredOutputCache(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var settings = configuration.GetSection("OutputCacheSettings").Get<OutputCacheSettings>();
        if (settings is null || !settings.Enabled)
            return services;

        var redisOptions = settings.RedisOptions;
        if (redisOptions is not null && !string.IsNullOrWhiteSpace(redisOptions.Configuration))
        {
            services.AddStackExchangeRedisOutputCache(options =>
            {
                options.Configuration = redisOptions.Configuration;

                if (redisOptions.ConfigurationOptions is not null)
                    options.ConfigurationOptions = redisOptions.ConfigurationOptions;

                options.InstanceName = "{output-cache}:" + (string.IsNullOrWhiteSpace(redisOptions.InstanceName)
                    ? AppEnvironment.AssemblyName?.Name
                    : redisOptions.InstanceName);
            });
        }

        services.AddOutputCache(options =>
        {
            options.AddPolicy(PolicyOutputCacheDefualt.NoCache, policy => policy.NoCache());
            options.AddPolicy(PolicyOutputCacheDefualt.NoLock, policy => policy.SetLocking(false));

            if (settings.Policies.Count == 0)
                return;

            foreach (var policy in settings.Policies)
            {
                if (string.IsNullOrWhiteSpace(policy.Name))
                    continue;

                options.AddPolicy(policy.Name, ctx =>
                {
                    ctx.Cache();
                    ctx.Expire(TimeSpan.FromSeconds(policy.DurationSeconds > 0 ? policy.DurationSeconds : 30));

                    if (policy.VaryByQueryString?.Length > 0)
                        ctx.SetVaryByQuery(policy.VaryByQueryString);

                    if (policy.VaryByHeader?.Length > 0)
                        ctx.SetVaryByHeader(policy.VaryByHeader);

                    if (!policy.VaryByRole && string.IsNullOrWhiteSpace(policy.Tag))
                        return;

                    ctx.SetCacheKeyPrefix(httpContext =>
                    {
                        var prefix = new StringBuilder();

                        if (policy.VaryByRole)
                        {
                            var role = httpContext.User.FindFirstValue(ClaimTypes.Role);
                            if (!string.IsNullOrWhiteSpace(role))
                                prefix.Append("role:").Append(role).Append('|');
                        }

                        if (!string.IsNullOrWhiteSpace(policy.Tag))
                        {
                            var tag = ReplaceRoutePlaceholders(policy.Tag, httpContext.Request.RouteValues);
                            if (!string.IsNullOrWhiteSpace(tag))
                                prefix.Append(tag);
                        }

                        return prefix.ToString();
                    });
                });
            }
        });

        return services;
    }

    private static string ReplaceRoutePlaceholders(string template, RouteValueDictionary routeValues)
    {
        if (string.IsNullOrEmpty(template))
            return template ?? string.Empty;

        foreach (var (key, value) in routeValues)
        {
            if (value is not null)
                template = template.Replace($"{{{key}}}", value.ToString());
        }

        return template;
    }

    public static void UseCacheMiddleware(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseResponseCompression();

        var outputCachingEnabled = app.Configuration.GetValue("OutputCacheSettings:Enabled", false);
        if(outputCachingEnabled)
            app.UseOutputCache();

        var responseCachingEnabled = app.Configuration.GetValue("ResponseCacheOptions:Enabled", false);
        if (responseCachingEnabled)
            app.UseResponseCaching();
    }
}