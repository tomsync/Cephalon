using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Cephalon.Extensions.Entities;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Snowfake.ef;
using Snowfake.ix;
using System.Linq.Expressions;
using System.Reflection;

namespace Cephalon.Core.Infrastructures;

public abstract class CephalonDbContextBase<TContext> : DbContext
    where TContext : DbContext
{
    private static readonly MethodInfo s_buildTenantFilterMethod = typeof(CephalonDbContextBase<TContext>)
        .GetMethod(nameof(BuildTenantFilterCore), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly ITenantContextAccessor? _tenantContextAccessor;
    private readonly MultiTenancySettings _multiTenancySettings;

    protected CephalonDbContextBase(
        DbContextOptions options,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null)
        : base(options)
    {
        _tenantContextAccessor = tenantContextAccessor;
        _multiTenancySettings = multiTenancySettings ?? new MultiTenancySettings();
    }

    protected DatabaseProviderKind current_database_provider
        => ResolveDatabaseProvider(Database.ProviderName);

    protected bool is_postgresql => current_database_provider == DatabaseProviderKind.PostgreSql;
    protected bool is_mysql => current_database_provider == DatabaseProviderKind.MySql;
    protected bool is_oracle => current_database_provider == DatabaseProviderKind.Oracle;
    protected bool is_sqlserver => current_database_provider == DatabaseProviderKind.SqlServer;
    protected bool is_sqlite => current_database_provider == DatabaseProviderKind.Sqlite;
    protected bool is_cosmos_db => current_database_provider == DatabaseProviderKind.CosmosDb;
    protected bool is_mongo_db => current_database_provider == DatabaseProviderKind.MongoDb;
    protected bool is_multi_tenancy_enabled => _multiTenancySettings.Enabled;
    protected TenantContext current_tenant_context => _tenantContextAccessor?.Current ?? TenantContext.Disabled;
    protected Sfid? current_tenant_id => current_tenant_context.tenant_id;

    protected void ThrowIfDocumentDatabaseProviderIsConfigured(string contextName)
    {
        if (current_database_provider is not (DatabaseProviderKind.CosmosDb or DatabaseProviderKind.MongoDb))
            return;

        throw new NotSupportedException(
            $"{contextName} currently uses relational model mapping. Configure a dedicated DbContext for '{current_database_provider}' with document-specific mapping.");
    }

    protected static void ConfigureAuditableEntity<TEntity>(EntityTypeBuilder<TEntity> entity)
        where TEntity : class, IAuditableEntity
    {
        entity.Property(x => x.created_at)
            .HasColumnName("created_at")
            .IsRequired();

        entity.Property(x => x.created_by)
            .HasColumnName("created_by")
            .HasMaxLength(200);

        entity.Property(x => x.updated_at)
            .HasColumnName("updated_at");

        entity.Property(x => x.updated_by)
            .HasColumnName("updated_by")
            .HasMaxLength(200);

        entity.Property(x => x.deleted_at)
            .HasColumnName("deleted_at");

        entity.Property(x => x.deleted_by)
            .HasColumnName("deleted_by")
            .HasMaxLength(200);
    }

    protected static void ConfigureTenantOwnedEntity<TEntity>(EntityTypeBuilder<TEntity> entity)
        where TEntity : class, ITenantOwnedEntity
    {
        entity.Property(x => x.tenant_id)
            .HasColumnName("tenant_id")
            .HasSnowfakeConversion()
            .IsRequired();

        entity.HasIndex(x => x.tenant_id);
    }

    protected static PropertyBuilder<Sfid?> ConfigureNullableSfidProperty(
        PropertyBuilder<Sfid?> propertyBuilder,
        string columnName)
    {
        propertyBuilder
            .HasColumnName(columnName)
            .HasConversion(
                value => value.HasValue ? value.Value.Value : (long?)null,
                value => value.HasValue ? Sfid.FromInt64(value.Value) : null);

        propertyBuilder.Metadata.SetValueComparer(new ValueComparer<Sfid?>(
            (left, right) => left == right,
            value => value.HasValue ? value.Value.GetHashCode() : 0,
            value => value));

        return propertyBuilder;
    }

    protected LambdaExpression? BuildTenantFilter(Type entityType)
    {
        if (!is_multi_tenancy_enabled)
            return null;

        if (!typeof(ITenantOwnedEntity).IsAssignableFrom(entityType))
            return null;

        return (LambdaExpression?)s_buildTenantFilterMethod
            .MakeGenericMethod(entityType)
            .Invoke(this, null);
    }

    protected void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        if (!is_multi_tenancy_enabled)
            return;

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Select(x => x.ClrType))
        {
            var tenantFilter = BuildTenantFilter(entityType);
            if (tenantFilter is not null)
                modelBuilder.Entity(entityType).HasQueryFilter(tenantFilter);
        }
    }

    internal static DatabaseProviderKind ResolveDatabaseProvider(string? providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
            return DatabaseProviderKind.Unknown;

        if (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.PostgreSql;

        if (providerName.Contains("MySql", StringComparison.OrdinalIgnoreCase)
            || providerName.Contains("MySQL", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.MySql;

        if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.Oracle;

        if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.SqlServer;

        if (providerName.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.Sqlite;

        if (providerName.Contains("Cosmos", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.CosmosDb;

        if (providerName.Contains("MongoDB", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.MongoDb;

        if (providerName.Contains("InMemory", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.InMemory;

        return DatabaseProviderKind.Unknown;
    }

    private Expression<Func<TEntity, bool>> BuildTenantFilterCore<TEntity>()
        where TEntity : class, ITenantOwnedEntity
        // Avoid Nullable<T>.Value in query filters because EF may evaluate captured
        // members independently while parameterizing the expression.
        => entity => !is_multi_tenancy_enabled
            || !current_tenant_id.HasValue
            || entity.tenant_id == current_tenant_id.GetValueOrDefault();
}
