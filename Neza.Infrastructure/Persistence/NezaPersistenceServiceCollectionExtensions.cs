using Cephalon.Core.Infrastructures;
using Cephalon.Core.Persistence;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Neza.Infrastructure.Multitenancy;

namespace Neza.Infrastructure.Persistence;

public static class NezaPersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddNezaPersistence(
        this IServiceCollection services,
        IConfiguration configuration,
        string migrationsAssemblyName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<DatabaseMigrationSettings>(configuration.GetSection(DatabaseMigrationSettings.SectionName));
        services.Configure<RecordHistoryOptions>(configuration.GetSection(RecordHistoryOptions.SectionName));

        services.AddConfiguredDbContext<WriteDbContext, NezaWriteDbContext>(
            configuration,
            "Databases:Write",
            "WriteDb",
            migrationsAssemblyName);

        services.AddConfiguredDbContext<NezaTenantManagementDbContext>(
            configuration,
            "Databases:Write",
            "WriteDb",
            migrationsAssemblyName,
            enableTenantRouting: false);

        services.AddConfiguredDbContext<ReadDbContext, NezaReadDbContext>(
            configuration,
            "Databases:Read",
            "ReadDb",
            migrationsAssemblyName,
            DbContextRegistrationMode.Pooled,
            options => options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

        services.AddConfiguredDbContext<OutboxDbContext, NezaOutboxDbContext>(
            configuration,
            "Databases:Outbox",
            "OutboxDb",
            migrationsAssemblyName);

        services.AddConfiguredDbContext<RecordHistoryDbContext, NezaHistoryDbContext>(
            configuration,
            "Databases:History",
            "HistoryDb",
            migrationsAssemblyName);

        services.AddDatabaseMigrationOrchestration();
        services.AddEfCoreMigrationTarget<NezaWriteDbContext>("write");
        services.AddEfCoreMigrationTarget<NezaReadDbContext>("read");
        services.AddEfCoreMigrationTarget<NezaOutboxDbContext>(
            "outbox",
            serviceProvider =>
                serviceProvider.GetService<IOptions<OutboxOptions>>()?.Value.Provider == OutboxProvider.EfCoreSeparateDb);
        services.AddEfCoreMigrationTarget<NezaHistoryDbContext>(
            "history",
            _ => ShouldApplyHistoryMigrations(configuration));

        services.AddScoped<NezaTenantDbContextFactory>(serviceProvider =>
            new NezaTenantDbContextFactory(
                configuration,
                serviceProvider.GetRequiredService<IOptions<MultiTenancySettings>>(),
                migrationsAssemblyName));
        services.AddScoped<ITenantRegistryStore, EfCoreTenantRegistryStore<NezaTenantManagementDbContext>>();
        services.AddScoped<ITenantDataMigrationTarget, NezaWriteTenantDataMigrationTarget>();
        services.AddScoped<ITenantDataMigrationTarget, NezaReadTenantDataMigrationTarget>();
        services.AddScoped<ITenantDataMigrationTarget, NezaOutboxTenantDataMigrationTarget>();

        return services;
    }

    private static bool ShouldApplyHistoryMigrations(IConfiguration configuration)
    {
        var historyOptions = configuration.GetSection(RecordHistoryOptions.SectionName).Get<RecordHistoryOptions>()
            ?? new RecordHistoryOptions();
        if (!historyOptions.Enabled)
            return false;

        var provider = configuration.GetSection("Databases:History").Get<DatabaseConnectionSettings>()?.Provider
            ?? DatabaseProviderKind.PostgreSql;

        return provider is not (DatabaseProviderKind.InMemory or DatabaseProviderKind.CosmosDb or DatabaseProviderKind.MongoDb);
    }
}
