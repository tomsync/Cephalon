using Cephalon.Core.Contracts;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Policy;
using Cephalon.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupCache
{
    public static void AddCacheServices(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddConfiguredDistributedCache(builder.Configuration);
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

    private static IServiceCollection AddConfiguredDistributedCache(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var settings = configuration.GetSection(DistributedCacheSettings.SectionName).Get<DistributedCacheSettings>() ?? new();
        if (!settings.Enabled || settings.Provider == CacheProvider.Memory)
        {
            services.AddDistributedMemoryCache();
            return services;
        }

        services.AddConfiguredRedis(configuration);

        var redisOptions = configuration.GetSection(RedisConnectionOptions.SectionName).Get<RedisConnectionOptions>() ?? new();
        if (!redisOptions.IsConfigured())
            throw new InvalidOperationException("DistributedCache is configured to use Redis but RedisConnection is missing.");

        services.AddStackExchangeRedisCache(options =>
        {
            options.ConfigurationOptions = redisOptions.ToConfigurationOptions();
            options.InstanceName = settings.InstanceName;
        });

        return services;
    }

    private static IServiceCollection AddConfiguredOutputCache(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var settings = configuration.GetSection("OutputCacheSettings").Get<OutputCacheSettings>();
        if (settings is null || !settings.Enabled)
            return services;

        if (settings.Provider == CacheProvider.Redis)
        {
            services.AddConfiguredRedis(configuration);

            var redisOptions = configuration.GetSection(RedisConnectionOptions.SectionName).Get<RedisConnectionOptions>() ?? new();
            if (!redisOptions.IsConfigured())
                throw new InvalidOperationException("OutputCacheSettings is configured to use Redis but RedisConnection is missing.");

            services.AddStackExchangeRedisOutputCache(options =>
            {
                options.ConfigurationOptions = redisOptions.ToConfigurationOptions();
                options.InstanceName = "{output-cache}:" + (string.IsNullOrWhiteSpace(settings.InstanceName)
                    ? AppEnvironment.AssemblyName?.Name
                    : settings.InstanceName);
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

                options.AddPolicy(policy.Name, context =>
                {
                    context.Cache();
                    context.Expire(TimeSpan.FromSeconds(policy.DurationSeconds > 0 ? policy.DurationSeconds : 30));

                    if (policy.VaryByQueryString?.Length > 0)
                        context.SetVaryByQuery(policy.VaryByQueryString);

                    if (policy.VaryByHeader?.Length > 0)
                        context.SetVaryByHeader(policy.VaryByHeader);

                    if (!policy.VaryByRole && string.IsNullOrWhiteSpace(policy.Tag))
                        return;

                    context.SetCacheKeyPrefix(httpContext =>
                    {
                        var prefix = new System.Text.StringBuilder();

                        if (policy.VaryByRole)
                        {
                            var role = httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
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

    private static string ReplaceRoutePlaceholders(string template, Microsoft.AspNetCore.Routing.RouteValueDictionary routeValues)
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
        if (outputCachingEnabled)
            app.UseOutputCache();

        var responseCachingEnabled = app.Configuration.GetValue("ResponseCacheOptions:Enabled", false);
        if (responseCachingEnabled)
            app.UseResponseCaching();
    }
}
