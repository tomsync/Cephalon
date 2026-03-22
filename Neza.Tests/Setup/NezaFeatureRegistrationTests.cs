using Cephalon.Core.Http;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Neza.Features;
using Neza.Features.Identity;
using Neza.Features.Tenants;
using Neza.Features.Users;

namespace Neza.Tests.Setup;

public class NezaFeatureRegistrationTests
{
    [Fact]
    public void AddNezaFeatures_ShouldAutoRegisterVersionedEndpoints()
    {
        var services = new ServiceCollection();

        services.AddNezaFeatures();

        var endpoints = services
            .BuildServiceProvider()
            .GetServices<IVersionedEndpoint>()
            .ToArray();

        endpoints.Should().Contain(endpoint => endpoint.GetType() == typeof(UsersEndpoints));
        endpoints.Should().Contain(endpoint => endpoint.GetType() == typeof(IdentityEndpoints));
        endpoints.Should().Contain(endpoint => endpoint.GetType() == typeof(TenantEndpoints));
    }
}
