using Cephalon.Core.Setup;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Neza.Infrastructure.Persistence;
using System.Reflection;

namespace Neza.Api.DesignTime;

public abstract class DesignTimeDbContextFactoryBase<TContext> : IDesignTimeDbContextFactory<TContext>
    where TContext : DbContext
{
    protected abstract string SettingsSectionPath { get; }
    protected abstract string DefaultConnectionStringName { get; }
    protected abstract TContext CreateContext(DbContextOptions<TContext> options);

    public TContext CreateDbContext(string[] args)
    {
        var projectPath = ResolveProjectPath();
        var environmentName = ConfigurationFileLoader.ResolveHostEnvironmentName(
            args,
            fallbackEnvironmentName: "Development");
        var configuration = new ConfigurationBuilder()
            .SetBasePath(projectPath)
            .AddCephalonConfigurationFiles(projectPath, environmentName, typeof(Program).Assembly, args)
            .Build();

        var optionsBuilder = new DbContextOptionsBuilder<TContext>();
        optionsBuilder.UseConfiguredDatabase(
            configuration,
            SettingsSectionPath,
            DefaultConnectionStringName,
            typeof(Program).Assembly.GetName().Name);

        return CreateContext(optionsBuilder.Options);
    }

    private static string ResolveProjectPath()
    {
        var currentDirectory = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(currentDirectory, "Neza.Api.csproj")))
            return currentDirectory;

        var projectDirectory = Path.Combine(currentDirectory, "Neza.Api");
        if (File.Exists(Path.Combine(projectDirectory, "Neza.Api.csproj")))
            return projectDirectory;

        return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
            ?? currentDirectory;
    }
}
