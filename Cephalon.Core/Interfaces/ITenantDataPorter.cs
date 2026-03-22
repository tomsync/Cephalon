using Cephalon.Core.Multitenancy;

namespace Cephalon.Core.Interfaces;

public interface ITenantDataPorter
{
    Task EnsureTenantDatabasesMigratedAsync(TenantContext tenantContext, CancellationToken cancellationToken);
    Task MigrateAsync(TenantDatabaseMigrationPlan migrationPlan, CancellationToken cancellationToken);
}
