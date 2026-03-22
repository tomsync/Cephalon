using Cephalon.Core.Setup;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Neza.Infrastructure;

namespace Neza.Features;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddNezaFeatures(this IServiceCollection services)
    {
        services.AddNezaInfrastructure();
        services.AddVersionedEndpoints(typeof(DependencyInjectionExtensions).Assembly);
        return services;
    }

    public static IServiceCollection AddNezaFeatures(
        this IServiceCollection services,
        IConfiguration configuration,
        string migrationsAssemblyName)
    {
        services.AddNezaInfrastructure(configuration, migrationsAssemblyName);
        services.AddVersionedEndpoints(typeof(DependencyInjectionExtensions).Assembly);
        return services;
    }

    public static IEndpointRouteBuilder MapNezaApi(this IEndpointRouteBuilder endpoints, IConfiguration configuration)
    {
        endpoints.MapVersionedApi(configuration);
        return endpoints;
    }
}
