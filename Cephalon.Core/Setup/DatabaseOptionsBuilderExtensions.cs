using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.EntityFrameworkCore.Extensions;

namespace Cephalon.Core.Setup;

public static class DatabaseOptionsBuilderExtensions
{
    public static DbContextOptionsBuilder UseConfiguredDatabase(
        this DbContextOptionsBuilder optionsBuilder,
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        string settingsSectionPath,
        string defaultConnectionStringName,
        string? migrationsAssemblyName = null,
        bool enableTenantRouting = true)
    {
        var settings = configuration.GetSection(settingsSectionPath).Get<DatabaseConnectionSettings>()
            ?? new DatabaseConnectionSettings();
        var runtimeSettings = ResolveRuntimeSettings(configuration, settingsSectionPath);

        if (enableTenantRouting)
        {
            var tenantContextAccessor = serviceProvider.GetService<Cephalon.Core.Interfaces.ITenantContextAccessor>();
            var multiTenancySettings = serviceProvider.GetService<IOptions<MultiTenancySettings>>()?.Value ?? new MultiTenancySettings();
            var tenantContext = tenantContextAccessor?.Current ?? TenantContext.Disabled;

            if (multiTenancySettings.Enabled
                && tenantContext.resolved
                && tenantContext.uses_dedicated_database
                && TenantDatabaseRole.TryGetRoute(tenantContext.database_routes, defaultConnectionStringName, out var databaseRoute)
                && databaseRoute.enabled)
            {
                var connectionString = ResolveConnectionString(
                    configuration,
                    defaultConnectionStringName,
                    databaseRoute.connection_string_name,
                    databaseRoute.connection_string);

                return optionsBuilder.UseConfiguredDatabase(
                    databaseRoute.provider,
                    connectionString,
                    string.IsNullOrWhiteSpace(databaseRoute.database_name) ? defaultConnectionStringName : databaseRoute.database_name,
                    runtimeSettings,
                    migrationsAssemblyName);
            }
        }

        return optionsBuilder.UseConfiguredDatabase(
            configuration,
            settings,
            defaultConnectionStringName,
            runtimeSettings,
            migrationsAssemblyName);
    }

    public static DbContextOptionsBuilder UseConfiguredDatabase(
        this DbContextOptionsBuilder optionsBuilder,
        IConfiguration configuration,
        string settingsSectionPath,
        string defaultConnectionStringName,
        string? migrationsAssemblyName = null)
    {
        var settings = configuration.GetSection(settingsSectionPath).Get<DatabaseConnectionSettings>()
            ?? new DatabaseConnectionSettings();
        var runtimeSettings = ResolveRuntimeSettings(configuration, settingsSectionPath);

        return optionsBuilder.UseConfiguredDatabase(
            configuration,
            settings,
            defaultConnectionStringName,
            runtimeSettings,
            migrationsAssemblyName);
    }

    public static DbContextOptionsBuilder UseConfiguredDatabase(
        this DbContextOptionsBuilder optionsBuilder,
        IConfiguration configuration,
        DatabaseConnectionSettings settings,
        string defaultConnectionStringName,
        DatabaseRuntimeSettings? runtimeSettings = null,
        string? migrationsAssemblyName = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var provider = settings.Provider;
        var databaseName = string.IsNullOrWhiteSpace(settings.DatabaseName)
            ? defaultConnectionStringName
            : settings.DatabaseName;
        string? connectionString = null;

        if (ProviderRequiresConnectionString(provider))
        {
            var connectionStringName = string.IsNullOrWhiteSpace(settings.ConnectionStringName)
                ? defaultConnectionStringName
                : settings.ConnectionStringName;

            connectionString = configuration.GetConnectionString(connectionStringName);
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException($"Connection string '{connectionStringName}' is required.");
        }

        return optionsBuilder.UseConfiguredDatabase(
            provider,
            connectionString,
            databaseName,
            runtimeSettings,
            migrationsAssemblyName);
    }

    public static DbContextOptionsBuilder UseConfiguredDatabase(
        this DbContextOptionsBuilder optionsBuilder,
        DatabaseProviderKind provider,
        string? connectionString,
        string? databaseName = null,
        DatabaseRuntimeSettings? runtimeSettings = null,
        string? migrationsAssemblyName = null)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);

        runtimeSettings ??= new DatabaseRuntimeSettings();
        ConfigureCommonRuntimeOptions(optionsBuilder, runtimeSettings);

        return provider switch
        {
            DatabaseProviderKind.InMemory => UseInMemory(optionsBuilder, databaseName),
            DatabaseProviderKind.PostgreSql => UsePostgreSql(optionsBuilder, provider, connectionString, runtimeSettings, migrationsAssemblyName),
            DatabaseProviderKind.MySql => UseMySql(optionsBuilder, provider, connectionString, runtimeSettings, migrationsAssemblyName),
            DatabaseProviderKind.Oracle => UseOracle(optionsBuilder, provider, connectionString, runtimeSettings, migrationsAssemblyName),
            DatabaseProviderKind.SqlServer => UseSqlServer(optionsBuilder, provider, connectionString, runtimeSettings, migrationsAssemblyName),
            DatabaseProviderKind.Sqlite => UseSqlite(optionsBuilder, provider, connectionString, runtimeSettings, migrationsAssemblyName),
            DatabaseProviderKind.CosmosDb => UseCosmos(optionsBuilder, provider, connectionString, databaseName),
            DatabaseProviderKind.MongoDb => UseMongoDb(optionsBuilder, provider, connectionString, databaseName),
            _ => throw new NotSupportedException($"Database provider '{provider}' is not supported.")
        };
    }

    private static DbContextOptionsBuilder UseInMemory(DbContextOptionsBuilder optionsBuilder, string? databaseName)
        => optionsBuilder.UseInMemoryDatabase(string.IsNullOrWhiteSpace(databaseName) ? "cephalon" : databaseName);

    private static DbContextOptionsBuilder UsePostgreSql(
        DbContextOptionsBuilder optionsBuilder,
        DatabaseProviderKind provider,
        string? connectionString,
        DatabaseRuntimeSettings runtimeSettings,
        string? migrationsAssemblyName)
        => optionsBuilder.UseNpgsql(
            EnsureRequiredConnectionString(provider, connectionString),
            npgsqlOptions =>
            {
                ConfigureRelationalProvider(npgsqlOptions, runtimeSettings, migrationsAssemblyName);
                if (runtimeSettings.EnableRetryOnFailure)
                {
                    npgsqlOptions.EnableRetryOnFailure(
                        Math.Max(1, runtimeSettings.MaxRetryCount),
                        TimeSpan.FromSeconds(Math.Max(1, runtimeSettings.MaxRetryDelaySeconds)),
                        errorCodesToAdd: null);
                }
            });

    private static DbContextOptionsBuilder UseMySql(
        DbContextOptionsBuilder optionsBuilder,
        DatabaseProviderKind provider,
        string? connectionString,
        DatabaseRuntimeSettings runtimeSettings,
        string? migrationsAssemblyName)
        => optionsBuilder.UseMySQL(
            EnsureRequiredConnectionString(provider, connectionString),
            mySqlOptions =>
            {
                ConfigureRelationalProvider(mySqlOptions, runtimeSettings, migrationsAssemblyName);
                if (runtimeSettings.EnableRetryOnFailure)
                    mySqlOptions.EnableRetryOnFailure(Math.Max(1, runtimeSettings.MaxRetryCount));
            });

    private static DbContextOptionsBuilder UseOracle(
        DbContextOptionsBuilder optionsBuilder,
        DatabaseProviderKind provider,
        string? connectionString,
        DatabaseRuntimeSettings runtimeSettings,
        string? migrationsAssemblyName)
        => optionsBuilder.UseOracle(
            EnsureRequiredConnectionString(provider, connectionString),
            oracleOptions => ConfigureRelationalProvider(oracleOptions, runtimeSettings, migrationsAssemblyName));

    private static DbContextOptionsBuilder UseSqlServer(
        DbContextOptionsBuilder optionsBuilder,
        DatabaseProviderKind provider,
        string? connectionString,
        DatabaseRuntimeSettings runtimeSettings,
        string? migrationsAssemblyName)
        => optionsBuilder.UseSqlServer(
            EnsureRequiredConnectionString(provider, connectionString),
            sqlServerOptions =>
            {
                ConfigureRelationalProvider(sqlServerOptions, runtimeSettings, migrationsAssemblyName);
                if (runtimeSettings.EnableRetryOnFailure)
                {
                    sqlServerOptions.EnableRetryOnFailure(
                        Math.Max(1, runtimeSettings.MaxRetryCount),
                        TimeSpan.FromSeconds(Math.Max(1, runtimeSettings.MaxRetryDelaySeconds)),
                        errorNumbersToAdd: null);
                }
            });

    private static DbContextOptionsBuilder UseSqlite(
        DbContextOptionsBuilder optionsBuilder,
        DatabaseProviderKind provider,
        string? connectionString,
        DatabaseRuntimeSettings runtimeSettings,
        string? migrationsAssemblyName)
        => optionsBuilder.UseSqlite(
            EnsureRequiredConnectionString(provider, connectionString),
            sqliteOptions => ConfigureRelationalProvider(sqliteOptions, runtimeSettings, migrationsAssemblyName));

    private static DbContextOptionsBuilder UseCosmos(
        DbContextOptionsBuilder optionsBuilder,
        DatabaseProviderKind provider,
        string? connectionString,
        string? databaseName)
        => optionsBuilder.UseCosmos(
            EnsureRequiredConnectionString(provider, connectionString),
            EnsureRequiredDatabaseName(provider, databaseName));

    private static DbContextOptionsBuilder UseMongoDb(
        DbContextOptionsBuilder optionsBuilder,
        DatabaseProviderKind provider,
        string? connectionString,
        string? databaseName)
        => optionsBuilder.UseMongoDB(
            EnsureRequiredConnectionString(provider, connectionString),
            EnsureRequiredDatabaseName(provider, databaseName));

    private static void ConfigureCommonRuntimeOptions(
        DbContextOptionsBuilder optionsBuilder,
        DatabaseRuntimeSettings runtimeSettings)
    {
        if (runtimeSettings.EnableDetailedErrors)
            optionsBuilder.EnableDetailedErrors();

        if (runtimeSettings.EnableSensitiveDataLogging)
            optionsBuilder.EnableSensitiveDataLogging();
    }

    private static DatabaseRuntimeSettings ResolveRuntimeSettings(
        IConfiguration configuration,
        string settingsSectionPath)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var runtimeSettings = configuration.GetSection(DatabaseRuntimeSettings.SectionName).Get<DatabaseRuntimeSettings>()
            ?? new DatabaseRuntimeSettings();
        var overrides = configuration.GetSection($"{settingsSectionPath}:Runtime").Get<DatabaseRuntimeSettingsOverrides>();
        if (overrides is null)
            return runtimeSettings;

        return new DatabaseRuntimeSettings
        {
            EnableDetailedErrors = overrides.EnableDetailedErrors ?? runtimeSettings.EnableDetailedErrors,
            EnableSensitiveDataLogging = overrides.EnableSensitiveDataLogging ?? runtimeSettings.EnableSensitiveDataLogging,
            EnableRetryOnFailure = overrides.EnableRetryOnFailure ?? runtimeSettings.EnableRetryOnFailure,
            MaxRetryCount = overrides.MaxRetryCount ?? runtimeSettings.MaxRetryCount,
            MaxRetryDelaySeconds = overrides.MaxRetryDelaySeconds ?? runtimeSettings.MaxRetryDelaySeconds,
            CommandTimeoutSeconds = overrides.CommandTimeoutSeconds ?? runtimeSettings.CommandTimeoutSeconds,
            MaxBatchSize = overrides.MaxBatchSize ?? runtimeSettings.MaxBatchSize
        };
    }

    private static void ConfigureRelationalProvider<TBuilder, TExtension>(
        RelationalDbContextOptionsBuilder<TBuilder, TExtension> optionsBuilder,
        DatabaseRuntimeSettings runtimeSettings,
        string? migrationsAssemblyName)
        where TBuilder : RelationalDbContextOptionsBuilder<TBuilder, TExtension>
        where TExtension : RelationalOptionsExtension, new()
    {
        if (runtimeSettings.CommandTimeoutSeconds > 0)
            optionsBuilder.CommandTimeout(runtimeSettings.CommandTimeoutSeconds);

        if (runtimeSettings.MaxBatchSize > 0)
            optionsBuilder.MaxBatchSize(runtimeSettings.MaxBatchSize);

        if (!string.IsNullOrWhiteSpace(migrationsAssemblyName))
            optionsBuilder.MigrationsAssembly(migrationsAssemblyName);
    }

    private static bool ProviderRequiresConnectionString(DatabaseProviderKind provider)
        => provider is not DatabaseProviderKind.InMemory and not DatabaseProviderKind.Unknown;

    private static string EnsureRequiredConnectionString(DatabaseProviderKind provider, string? connectionString)
        => !string.IsNullOrWhiteSpace(connectionString)
            ? connectionString
            : throw new InvalidOperationException($"A connection string is required for '{provider}'.");

    private static string? ResolveConnectionString(
        IConfiguration configuration,
        string defaultConnectionStringName,
        string? connectionStringName,
        string? connectionString)
    {
        if (!string.IsNullOrWhiteSpace(connectionString))
            return connectionString;

        var resolvedConnectionStringName = string.IsNullOrWhiteSpace(connectionStringName)
            ? defaultConnectionStringName
            : connectionStringName;

        return configuration.GetConnectionString(resolvedConnectionStringName);
    }

    private static string EnsureRequiredDatabaseName(DatabaseProviderKind provider, string? databaseName)
        => !string.IsNullOrWhiteSpace(databaseName)
            ? databaseName
            : throw new InvalidOperationException($"A database name is required for '{provider}'.");
}
