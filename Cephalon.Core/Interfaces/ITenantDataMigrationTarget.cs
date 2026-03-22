using Cephalon.Core.Multitenancy;

namespace Cephalon.Core.Interfaces;

public interface ITenantDataMigrationTarget
{
    string DatabaseRole { get; }
    Task EnsureSchemaAsync(TenantContext tenantContext, CancellationToken cancellationToken);
    Task MigrateAsync(TenantDatabaseMigrationPlan migrationPlan, CancellationToken cancellationToken);
}
