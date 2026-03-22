using Snowfake.ix;

namespace Cephalon.Core.Multitenancy;

public sealed record TenantDatabaseMigrationPlan(
    Sfid tenant_id,
    TenantDeploymentMode source_deployment_mode,
    TenantDeploymentMode target_deployment_mode,
    IReadOnlyDictionary<string, TenantDatabaseRoute> source_database_routes,
    IReadOnlyDictionary<string, TenantDatabaseRoute> target_database_routes);
