using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Snowfake.ix;

namespace Neza.Infrastructure.Multitenancy;

internal abstract class NezaTenantMigrationTargetBase<TDbContext> : ITenantDataMigrationTarget
    where TDbContext : DbContext
{
    protected NezaTenantMigrationTargetBase(NezaTenantDbContextFactory dbContextFactory)
    {
        DbContextFactory = dbContextFactory;
    }

    protected NezaTenantDbContextFactory DbContextFactory { get; }
    public abstract string DatabaseRole { get; }

    public virtual async Task EnsureSchemaAsync(TenantContext tenantContext, CancellationToken cancellationToken)
    {
        if (!tenantContext.uses_dedicated_database
            || !TenantDatabaseRole.TryGetRoute(tenantContext.database_routes, DatabaseRole, out var databaseRoute)
            || !databaseRoute.enabled)
        {
            return;
        }

        await using var targetDbContext = CreateDbContext(tenantContext);
        await targetDbContext.Database.MigrateAsync(cancellationToken);
    }

    public async Task MigrateAsync(TenantDatabaseMigrationPlan migrationPlan, CancellationToken cancellationToken)
    {
        var sourceTenantContext = DbContextFactory.CreateTenantContext(
            migrationPlan.tenant_id,
            migrationPlan.source_deployment_mode,
            migrationPlan.source_database_routes);
        var targetTenantContext = DbContextFactory.CreateTenantContext(
            migrationPlan.tenant_id,
            migrationPlan.target_deployment_mode,
            migrationPlan.target_database_routes);

        await using var sourceDbContext = CreateDbContext(sourceTenantContext);
        await using var targetDbContext = CreateDbContext(targetTenantContext);

        await targetDbContext.Database.MigrateAsync(cancellationToken);
        await ClearTargetTenantDataAsync(targetDbContext, migrationPlan.tenant_id, cancellationToken);
        await CopyTenantDataAsync(sourceDbContext, targetDbContext, migrationPlan.tenant_id, cancellationToken);
        await DeleteSourceTenantDataAsync(sourceDbContext, migrationPlan.tenant_id, cancellationToken);
    }

    protected abstract TDbContext CreateDbContext(TenantContext tenantContext);
    protected abstract Task ClearTargetTenantDataAsync(TDbContext targetDbContext, Sfid tenantId, CancellationToken cancellationToken);
    protected abstract Task CopyTenantDataAsync(TDbContext sourceDbContext, TDbContext targetDbContext, Sfid tenantId, CancellationToken cancellationToken);
    protected abstract Task DeleteSourceTenantDataAsync(TDbContext sourceDbContext, Sfid tenantId, CancellationToken cancellationToken);
}
