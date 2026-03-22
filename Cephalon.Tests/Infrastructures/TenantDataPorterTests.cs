using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Snowfake.ix;

namespace Cephalon.Tests.Infrastructures;

public sealed class TenantDataPorterTests
{
    [Fact]
    public async Task EnsureTenantDatabasesMigratedAsync_ShouldRunOnlyMatchingDedicatedTargets()
    {
        var writeTarget = new TestTenantDataMigrationTarget("write");
        var readTarget = new TestTenantDataMigrationTarget("read");
        var porter = new TenantDataPorter([writeTarget, readTarget], NullLogger<TenantDataPorter>.Instance);
        var tenantId = Sfid.FromInt64(1);
        var tenantContext = new TenantContext(
            enabled: true,
            resolved: true,
            tenant_id: tenantId,
            slug: "acme",
            normalized_slug: "acme",
            display_name: "Acme",
            owner_user_id: "owner-1",
            matched_host: "acme.lvh.me",
            is_system_owned_domain: true,
            deployment_mode: TenantDeploymentMode.DedicatedDatabase,
            database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase)
            {
                ["WriteDb"] = new("write", DatabaseProviderKind.Sqlite, null, "Data Source=:memory:", "tenant-write", true)
            });

        await porter.EnsureTenantDatabasesMigratedAsync(tenantContext, CancellationToken.None);

        writeTarget.EnsureSchemaCalls.Should().Be(1);
        readTarget.EnsureSchemaCalls.Should().Be(0);
    }

    [Fact]
    public async Task MigrateAsync_ShouldRunTargetsWhoseRolesAppearInMigrationPlan()
    {
        var writeTarget = new TestTenantDataMigrationTarget("write");
        var readTarget = new TestTenantDataMigrationTarget("read");
        var porter = new TenantDataPorter([writeTarget, readTarget], NullLogger<TenantDataPorter>.Instance);
        var migrationPlan = new TenantDatabaseMigrationPlan(
            tenant_id: Sfid.FromInt64(2),
            source_deployment_mode: TenantDeploymentMode.SharedDatabase,
            target_deployment_mode: TenantDeploymentMode.DedicatedDatabase,
            source_database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase),
            target_database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase)
            {
                ["read"] = new("read", DatabaseProviderKind.Sqlite, null, "Data Source=:memory:", "tenant-read", true)
            });

        await porter.MigrateAsync(migrationPlan, CancellationToken.None);

        writeTarget.MigrateCalls.Should().Be(0);
        readTarget.MigrateCalls.Should().Be(1);
    }

    private sealed class TestTenantDataMigrationTarget : ITenantDataMigrationTarget
    {
        public TestTenantDataMigrationTarget(string databaseRole)
        {
            DatabaseRole = databaseRole;
        }

        public string DatabaseRole { get; }
        public int EnsureSchemaCalls { get; private set; }
        public int MigrateCalls { get; private set; }

        public Task EnsureSchemaAsync(TenantContext tenantContext, CancellationToken cancellationToken)
        {
            EnsureSchemaCalls++;
            return Task.CompletedTask;
        }

        public Task MigrateAsync(TenantDatabaseMigrationPlan migrationPlan, CancellationToken cancellationToken)
        {
            MigrateCalls++;
            return Task.CompletedTask;
        }
    }
}
