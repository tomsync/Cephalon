using Cephalon.Core.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace Cephalon.Core.Setup.Middlewares;

internal static class RedisServiceRegistrationExtensions
{
    public static IServiceCollection AddConfiguredRedis(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<RedisConnectionOptions>(configuration.GetSection(RedisConnectionOptions.SectionName));

        var options = configuration.GetSection(RedisConnectionOptions.SectionName).Get<RedisConnectionOptions>() ?? new();
        if (!options.IsConfigured())
            return services;

        services.TryAddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(options.ToConfigurationOptions()));
        return services;
    }
}
