using Cephalon.Core.Setup;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Cephalon.Tests.Setup;

public class ApiVersionConfigurationExtensionsTests
{
    [Fact]
    public void GetConfiguredApiVersions_ShouldReadConfiguredVersions()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ApiVersions:0"] = "2",
                ["ApiVersions:1"] = "1",
                ["ApiVersions:2"] = "2"
            })
            .Build();

        var versions = configuration.GetConfiguredApiVersions();

        versions.Should().Equal(1, 2);
    }

    [Fact]
    public void GetConfiguredApiVersions_ShouldFallbackToDefaultVersion()
    {
        var configuration = new ConfigurationBuilder().Build();

        var versions = configuration.GetConfiguredApiVersions();

        versions.Should().Equal(1);
    }
}
