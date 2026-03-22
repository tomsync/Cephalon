using Cephalon.Core.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Reflection;

namespace Cephalon.Core.Setup;

public static class VersionedEndpointRegistrationExtensions
{
    public static IServiceCollection AddVersionedEndpoints(this IServiceCollection services, params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (assemblies is null || assemblies.Length == 0)
            return services;

        var endpointTypes = assemblies
            .Distinct()
            .SelectMany(assembly => assembly.DefinedTypes)
            .Where(type => type is { IsAbstract: false, IsInterface: false } && typeof(IVersionedEndpoint).IsAssignableFrom(type))
            .Select(type => type.AsType())
            .ToArray();

        foreach (var endpointType in endpointTypes)
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IVersionedEndpoint), endpointType));
        }

        return services;
    }

    public static IEndpointRouteBuilder MapVersionedApi(this IEndpointRouteBuilder endpoints, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return endpoints.MapVersionedApi(configuration.GetConfiguredApiVersions());
    }

    public static IEndpointRouteBuilder MapVersionedApi(this IEndpointRouteBuilder endpoints, IEnumerable<int> apiVersions)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(apiVersions);

        var endpointDefinitions = endpoints.ServiceProvider.GetServices<IVersionedEndpoint>().ToArray();

        foreach (var version in apiVersions
                     .Where(version => version > 0)
                     .Distinct()
                     .OrderBy(version => version))
        {
            var versionGroup = endpoints.MapGroup($"/api/v{version}")
                .WithGroupName($"v{version}");

            foreach (var endpoint in endpointDefinitions)
            {
                endpoint.Map(versionGroup, version);
            }
        }

        return endpoints;
    }
}
