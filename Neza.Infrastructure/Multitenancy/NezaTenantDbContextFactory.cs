using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Cephalon.Core.Setup;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Neza.Infrastructure.Persistence;
using Snowfake.ix;

namespace Neza.Infrastructure.Multitenancy;

internal sealed class NezaTenantDbContextFactory
{
    private readonly IConfiguration _configuration;
    private readonly MultiTenancySettings _multiTenancySettings;
    private readonly DatabaseRuntimeSettings _databaseRuntimeSettings;
    private readonly string _migrationsAssemblyName;

    public NezaTenantDbContextFactory(
        IConfiguration configuration,
        IOptions<MultiTenancySettings> multiTenancyOptions,
        string migrationsAssemblyName)
    {
        _configuration = configuration;
        _multiTenancySettings = multiTenancyOptions.Value;
        _databaseRuntimeSettings = configuration.GetSection(DatabaseRuntimeSettings.SectionName).Get<DatabaseRuntimeSettings>()
            ?? new DatabaseRuntimeSettings();
        _migrationsAssemblyName = migrationsAssemblyName;
    }

    public TenantContext CreateTenantContext(
        Sfid tenantId,
        TenantDeploymentMode deploymentMode,
        IReadOnlyDictionary<string, TenantDatabaseRoute> databaseRoutes)
        => new(
            enabled: true,
            resolved: true,
            tenant_id: tenantId,
            slug: null,
            normalized_slug: null,
            display_name: null,
            owner_user_id: null,
            matched_host: null,
            is_system_owned_domain: false,
            deployment_mode: deploymentMode,
            database_routes: databaseRoutes);

    public NezaWriteDbContext CreateWriteDbContext(TenantContext tenantContext)
    {
        var optionsBuilder = new DbContextOptionsBuilder<NezaWriteDbContext>();
        ConfigureOptions(optionsBuilder, tenantContext, "Databases:Write", "WriteDb");
        return new NezaWriteDbContext(
            optionsBuilder.Options,
            recordRules: null,
            abacContext: SystemAbacContext.Instance,
            tenantContextAccessor: CreateTenantContextAccessor(tenantContext),
            multiTenancyOptions: Options.Create(_multiTenancySettings));
    }

    public NezaReadDbContext CreateReadDbContext(TenantContext tenantContext)
    {
        var optionsBuilder = new DbContextOptionsBuilder<NezaReadDbContext>();
        ConfigureOptions(optionsBuilder, tenantContext, "Databases:Read", "ReadDb");
        optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);

        return new NezaReadDbContext(
            optionsBuilder.Options,
            tenantContextAccessor: CreateTenantContextAccessor(tenantContext),
            multiTenancyOptions: Options.Create(_multiTenancySettings));
    }

    public NezaOutboxDbContext CreateOutboxDbContext(TenantContext tenantContext)
    {
        var optionsBuilder = new DbContextOptionsBuilder<NezaOutboxDbContext>();
        ConfigureOptions(optionsBuilder, tenantContext, "Databases:Outbox", "OutboxDb");

        return new NezaOutboxDbContext(
            optionsBuilder.Options,
            tenantContextAccessor: CreateTenantContextAccessor(tenantContext),
            multiTenancyOptions: Options.Create(_multiTenancySettings));
    }

    private void ConfigureOptions<TContext>(
        DbContextOptionsBuilder<TContext> optionsBuilder,
        TenantContext tenantContext,
        string settingsSectionPath,
        string defaultConnectionStringName)
        where TContext : DbContext
    {
        if (tenantContext.uses_dedicated_database
            && TenantDatabaseRole.TryGetRoute(tenantContext.database_routes, defaultConnectionStringName, out var databaseRoute)
            && databaseRoute.enabled)
        {
            optionsBuilder.UseConfiguredDatabase(
                databaseRoute.provider,
                ResolveConnectionString(defaultConnectionStringName, databaseRoute),
                string.IsNullOrWhiteSpace(databaseRoute.database_name) ? defaultConnectionStringName : databaseRoute.database_name,
                ResolveRuntimeSettings(settingsSectionPath),
                _migrationsAssemblyName);
            return;
        }

        optionsBuilder.UseConfiguredDatabase(
            _configuration,
            settingsSectionPath,
            defaultConnectionStringName,
            _migrationsAssemblyName);
    }

    private string? ResolveConnectionString(string defaultConnectionStringName, TenantDatabaseRoute databaseRoute)
    {
        if (!string.IsNullOrWhiteSpace(databaseRoute.connection_string))
            return databaseRoute.connection_string;

        var connectionStringName = string.IsNullOrWhiteSpace(databaseRoute.connection_string_name)
            ? defaultConnectionStringName
            : databaseRoute.connection_string_name;

        return _configuration.GetConnectionString(connectionStringName);
    }

    private DatabaseRuntimeSettings ResolveRuntimeSettings(string settingsSectionPath)
    {
        var overrides = _configuration.GetSection($"{settingsSectionPath}:Runtime").Get<DatabaseRuntimeSettingsOverrides>();
        if (overrides is null)
            return _databaseRuntimeSettings;

        return new DatabaseRuntimeSettings
        {
            EnableDetailedErrors = overrides.EnableDetailedErrors ?? _databaseRuntimeSettings.EnableDetailedErrors,
            EnableSensitiveDataLogging = overrides.EnableSensitiveDataLogging ?? _databaseRuntimeSettings.EnableSensitiveDataLogging,
            EnableRetryOnFailure = overrides.EnableRetryOnFailure ?? _databaseRuntimeSettings.EnableRetryOnFailure,
            MaxRetryCount = overrides.MaxRetryCount ?? _databaseRuntimeSettings.MaxRetryCount,
            MaxRetryDelaySeconds = overrides.MaxRetryDelaySeconds ?? _databaseRuntimeSettings.MaxRetryDelaySeconds,
            CommandTimeoutSeconds = overrides.CommandTimeoutSeconds ?? _databaseRuntimeSettings.CommandTimeoutSeconds,
            MaxBatchSize = overrides.MaxBatchSize ?? _databaseRuntimeSettings.MaxBatchSize
        };
    }

    private static ITenantContextAccessor CreateTenantContextAccessor(TenantContext tenantContext)
    {
        var accessor = new TenantContextAccessor
        {
            Current = tenantContext
        };

        return accessor;
    }
}
