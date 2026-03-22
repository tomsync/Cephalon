using Cephalon.Core.Setup;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Cephalon.Tests.Setup;

public sealed class ConfigurationFileLoaderTests
{
    [Fact]
    public void AddCephalonConfigurationFiles_ShouldLoadModernConfigurationStructure()
    {
        var rootPath = Path.Combine(Path.GetTempPath(), "cephalon-config-" + GuidGenerator.NewString("N"));
        var configurationRoot = Path.Combine(rootPath, "Configurations");
        Directory.CreateDirectory(Path.Combine(configurationRoot, "Logs"));

        File.WriteAllText(Path.Combine(configurationRoot, "Setting.json"), """
            {
              "ApiVersions": [1]
            }
            """);
        File.WriteAllText(Path.Combine(configurationRoot, "Logs", "Development.json"), """
            {
              "Serilog": {
                "MinimumLevel": {
                  "Default": "Debug"
                }
              }
            }
            """);

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddCephalonConfigurationFiles(rootPath, "Development", userSecretsAssembly: null)
                .Build();

            configuration.GetSection("ApiVersions").Get<int[]>().Should().Equal(1);
            configuration["Serilog:MinimumLevel:Default"].Should().Be("Debug");
        }
        finally
        {
            if (Directory.Exists(rootPath))
                Directory.Delete(rootPath, recursive: true);
        }
    }

    [Fact]
    public void AddCephalonConfigurationFiles_ShouldLoadConnectionStringsFromAppSettingsEnvironmentFile()
    {
        var rootPath = Path.Combine(Path.GetTempPath(), "cephalon-config-" + GuidGenerator.NewString("N"));
        Directory.CreateDirectory(rootPath);

        File.WriteAllText(Path.Combine(rootPath, "appsettings.json"), """
            {
              "ConnectionStrings": {
                "WriteDb": "Host=base;Database=base_write;"
              }
            }
            """);

        File.WriteAllText(Path.Combine(rootPath, "appsettings.Development.json"), """
            {
              "ConnectionStrings": {
                "WriteDb": "Host=localhost;Database=dev_write;Username=postgres;Password=postgres",
                "ReadDb": "Host=localhost;Database=dev_read;Username=postgres;Password=postgres",
                "OutboxDb": "Host=localhost;Database=dev_outbox;Username=postgres;Password=postgres"
              }
            }
            """);

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddCephalonConfigurationFiles(rootPath, "Development", userSecretsAssembly: null)
                .Build();

            configuration.GetConnectionString("WriteDb")
                .Should().Be("Host=localhost;Database=dev_write;Username=postgres;Password=postgres");
            configuration.GetConnectionString("ReadDb")
                .Should().Be("Host=localhost;Database=dev_read;Username=postgres;Password=postgres");
            configuration.GetConnectionString("OutboxDb")
                .Should().Be("Host=localhost;Database=dev_outbox;Username=postgres;Password=postgres");
        }
        finally
        {
            if (Directory.Exists(rootPath))
                Directory.Delete(rootPath, recursive: true);
        }
    }

    [Theory]
    [InlineData(null, new string[0], "Development", "Development")]
    [InlineData("Staging", new string[0], "Development", "Staging")]
    [InlineData(null, new[] { "--environment", "Staging" }, "Development", "Staging")]
    [InlineData(null, new[] { "--env=Production" }, "Development", "Production")]
    public void ResolveEnvironmentName_ShouldRespectCommandOverride(
        string? environmentName,
        string[] args,
        string fallbackEnvironmentName,
        string expected)
    {
        var resolved = ConfigurationFileLoader.ResolveEnvironmentName(environmentName, args, fallbackEnvironmentName);

        resolved.Should().Be(expected);
    }

    [Theory]
    [InlineData("", "", "Development", "Development")]
    [InlineData("", "Staging", "Development", "Staging")]
    [InlineData("Production", "Staging", "Development", "Production")]
    public void ResolveHostEnvironmentName_ShouldRespectEnvironmentVariablePrecedence(
        string? dotnetEnvironmentName,
        string? aspNetCoreEnvironmentName,
        string fallbackEnvironmentName,
        string expected)
    {
        var resolved = ConfigurationFileLoader.ResolveHostEnvironmentName(
            args: [],
            dotnetEnvironmentName: dotnetEnvironmentName,
            aspNetCoreEnvironmentName: aspNetCoreEnvironmentName,
            fallbackEnvironmentName: fallbackEnvironmentName);

        resolved.Should().Be(expected);
    }

    [Fact]
    public void ResolveHostEnvironmentName_ShouldPreferCommandArgumentOverEnvironmentVariables()
    {
        var resolved = ConfigurationFileLoader.ResolveHostEnvironmentName(
            args: ["--environment", "Local"],
            dotnetEnvironmentName: "Production",
            aspNetCoreEnvironmentName: "Staging",
            fallbackEnvironmentName: "Development");

        resolved.Should().Be("Local");
    }
}
