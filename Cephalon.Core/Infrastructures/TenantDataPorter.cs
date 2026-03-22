using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using Microsoft.Extensions.Logging;

namespace Cephalon.Core.Infrastructures;

public sealed class TenantDataPorter : ITenantDataPorter
{
    private readonly IReadOnlyList<ITenantDataMigrationTarget> _targets;
    private readonly ILogger<TenantDataPorter> _logger;

    public TenantDataPorter(
        IEnumerable<ITenantDataMigrationTarget> targets,
        ILogger<TenantDataPorter> logger)
    {
        _targets = targets
            .OrderBy(target => target.DatabaseRole, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        _logger = logger;
    }

    public async Task EnsureTenantDatabasesMigratedAsync(TenantContext tenantContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantContext);

        if (!tenantContext.enabled || !tenantContext.uses_dedicated_database)
            return;

        foreach (var target in _targets)
        {
            if (!TenantDatabaseRole.TryGetRoute(tenantContext.database_routes, target.DatabaseRole, out var databaseRoute)
                || !databaseRoute.enabled)
            {
                continue;
            }

            _logger.LogInformation(
                "Ensuring tenant database schema for tenant {TenantId} and role {DatabaseRole}.",
                tenantContext.tenant_id,
                target.DatabaseRole);

            await target.EnsureSchemaAsync(tenantContext, cancellationToken);
        }
    }

    public async Task MigrateAsync(TenantDatabaseMigrationPlan migrationPlan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(migrationPlan);

        foreach (var target in _targets)
        {
            if (!ShouldRunTarget(target.DatabaseRole, migrationPlan))
                continue;

            _logger.LogInformation(
                "Migrating tenant {TenantId} data for database role {DatabaseRole} from {SourceMode} to {TargetMode}.",
                migrationPlan.tenant_id,
                target.DatabaseRole,
                migrationPlan.source_deployment_mode,
                migrationPlan.target_deployment_mode);

            await target.MigrateAsync(migrationPlan, cancellationToken);
        }
    }

    private static bool ShouldRunTarget(string databaseRole, TenantDatabaseMigrationPlan migrationPlan)
        => TenantDatabaseRole.TryGetRoute(migrationPlan.source_database_routes, databaseRole, out _)
            || TenantDatabaseRole.TryGetRoute(migrationPlan.target_database_routes, databaseRole, out _);
}
