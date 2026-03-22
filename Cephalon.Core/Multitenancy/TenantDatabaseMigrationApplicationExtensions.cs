using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cephalon.Core.Multitenancy;

public static class TenantDatabaseMigrationApplicationExtensions
{
    public static async Task ApplyDedicatedTenantDatabaseMigrationsAsync(this WebApplication app, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(app);

        var settings = app.Configuration.GetSection(MultiTenancySettings.SectionName).Get<MultiTenancySettings>()
            ?? new MultiTenancySettings();
        if (!settings.Enabled || !settings.ApplyDedicatedDatabaseMigrationsOnStartup)
            return;

        await using var scope = app.Services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("TenantDatabaseMigrations");
        var tenantRegistryStore = scope.ServiceProvider.GetService<ITenantRegistryStore>();
        var tenantDataPorter = scope.ServiceProvider.GetService<ITenantDataPorter>();

        if (tenantRegistryStore is null || tenantDataPorter is null)
            return;

        var tenantContexts = await tenantRegistryStore.ListDedicatedTenantsAsync(ct);
        foreach (var tenantContext in tenantContexts)
        {
            await tenantDataPorter.EnsureTenantDatabasesMigratedAsync(tenantContext, ct);
        }

        logger.LogInformation(
            "Dedicated tenant database migration run completed. Tenants processed: {TenantCount}",
            tenantContexts.Count);
    }
}
