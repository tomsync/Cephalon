using Cephalon.Core.Setup;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MultiTenancySettings = Cephalon.Core.Models.Settings.MultiTenancySettings;

namespace Cephalon.Core.Persistence;

public static class ConfiguredDbContextServiceCollectionExtensions
{
    public static IServiceCollection AddConfiguredDbContext<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string settingsSectionPath,
        string defaultConnectionStringName,
        string migrationsAssemblyName,
        DbContextRegistrationMode registrationMode = DbContextRegistrationMode.Scoped,
        Action<DbContextOptionsBuilder>? configureOptions = null,
        bool enableTenantRouting = true)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var multiTenancyEnabled = configuration.GetValue<bool>($"{MultiTenancySettings.SectionName}:Enabled");
        var usePooledRegistration = registrationMode == DbContextRegistrationMode.Pooled
            && !(enableTenantRouting && multiTenancyEnabled);

        Action<IServiceProvider, DbContextOptionsBuilder> configureDbContext = (serviceProvider, options) =>
        {
            options.UseConfiguredDatabase(
                serviceProvider,
                configuration,
                settingsSectionPath,
                defaultConnectionStringName,
                migrationsAssemblyName,
                enableTenantRouting);
            configureOptions?.Invoke(options);
        };

        if (usePooledRegistration)
        {
            services.AddDbContextPool<TContext>(configureDbContext);
        }
        else
        {
            services.AddDbContext<TContext>(configureDbContext);
        }

        return services;
    }

    public static IServiceCollection AddConfiguredDbContext<TService, TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string settingsSectionPath,
        string defaultConnectionStringName,
        string migrationsAssemblyName,
        DbContextRegistrationMode registrationMode = DbContextRegistrationMode.Scoped,
        Action<DbContextOptionsBuilder>? configureOptions = null,
        bool enableTenantRouting = true)
        where TService : class
        where TContext : DbContext, TService
    {
        services.AddConfiguredDbContext<TContext>(
            configuration,
            settingsSectionPath,
            defaultConnectionStringName,
            migrationsAssemblyName,
            registrationMode,
            configureOptions,
            enableTenantRouting);

        services.AddScoped<TService>(serviceProvider => serviceProvider.GetRequiredService<TContext>());
        return services;
    }
}
