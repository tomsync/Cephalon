using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Microsoft.Extensions.Options;
using Snowfake.ix;
using Snowfake.ix.Abstractions;

namespace Cephalon.Core.Infrastructures;

public sealed class TenantManagementService : ITenantManagementService
{
    private readonly ISfidGenerator _snowfakeGenerator;
    private readonly ITenantRegistryStore _tenantRegistryStore;
    private readonly ITenantDataPorter? _tenantDataPorter;
    private readonly MultiTenancySettings _multiTenancySettings;

    public TenantManagementService(
        ISfidGenerator snowfakeGenerator,
        ITenantRegistryStore tenantRegistryStore,
        IOptions<MultiTenancySettings> multiTenancyOptions,
        ITenantDataPorter? tenantDataPorter = null)
    {
        _snowfakeGenerator = snowfakeGenerator;
        _tenantRegistryStore = tenantRegistryStore;
        _tenantDataPorter = tenantDataPorter;
        _multiTenancySettings = multiTenancyOptions.Value;
    }

    public async Task<TenantContext> ProvisionTenantAsync(
        TenantProvisioningRequest request,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        var normalizedSlug = NormalizeSlug(request.slug);
        if (string.IsNullOrWhiteSpace(normalizedSlug))
            throw new InvalidOperationException("Tenant slug is required.");

        var existingTenant = await _tenantRegistryStore.FindTenantBySlugAsync(normalizedSlug, cancellationToken);
        if (existingTenant is not null)
            throw new InvalidOperationException($"Tenant slug '{normalizedSlug}' already exists.");

        var tenant = new TenantEntity
        {
            id = _snowfakeGenerator.Next<Sfid>(),
            name = request.name.Trim(),
            slug = normalizedSlug,
            normalized_slug = normalizedSlug,
            owner_user_id = NormalizeOptional(request.owner_user_id),
            tier = NormalizeOptional(request.tier),
            deployment_mode = request.deployment_mode,
            created_by = NormalizeOptional(actorUserId)
        };

        await _tenantRegistryStore.AddTenantAsync(tenant, cancellationToken);

        var systemHosts = ExpandSystemHosts(request.subdomains);
        foreach (var host in systemHosts.Skip(1))
        {
            await _tenantRegistryStore.AddDomainAsync(
                BuildDomain(tenant.id, host, TenantDomainKind.SystemSubdomain, isPrimary: false, isSystemOwned: true, actorUserId),
                cancellationToken);
        }

        var customDomains = NormalizeDistinctHosts(request.custom_domains);
        foreach (var host in customDomains.Skip(systemHosts.Count == 0 ? 1 : 0))
        {
            await _tenantRegistryStore.AddDomainAsync(
                BuildDomain(tenant.id, host, TenantDomainKind.CustomDomain, isPrimary: false, isSystemOwned: false, actorUserId),
                cancellationToken);
        }

        var primaryHost = systemHosts.FirstOrDefault() ?? customDomains.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(primaryHost))
        {
            await _tenantRegistryStore.AddDomainAsync(
                BuildDomain(
                    tenant.id,
                    primaryHost,
                    systemHosts.Contains(primaryHost, StringComparer.OrdinalIgnoreCase) ? TenantDomainKind.SystemSubdomain : TenantDomainKind.CustomDomain,
                    isPrimary: true,
                    isSystemOwned: systemHosts.Contains(primaryHost, StringComparer.OrdinalIgnoreCase),
                    actorUserId),
                cancellationToken);
        }

        foreach (var databaseRoute in request.database_routes.DistinctBy(x => x.database_role, StringComparer.OrdinalIgnoreCase))
        {
            var normalizedDatabaseRole = TenantDatabaseRole.Normalize(databaseRoute.database_role);
            if (string.IsNullOrWhiteSpace(normalizedDatabaseRole))
                continue;

            await _tenantRegistryStore.UpsertDatabaseMappingAsync(
                new TenantDatabaseMappingEntity
                {
                    id = _snowfakeGenerator.Next<Sfid>(),
                    tenant_id = tenant.id,
                    database_role = normalizedDatabaseRole,
                    provider = databaseRoute.provider,
                    connection_string_name = NormalizeOptional(databaseRoute.connection_string_name),
                    connection_string = NormalizeOptional(databaseRoute.connection_string),
                    database_name = NormalizeOptional(databaseRoute.database_name),
                    enabled = databaseRoute.enabled,
                    created_by = NormalizeOptional(actorUserId)
                },
                cancellationToken);
        }

        await ApplyModuleSubscriptionsAsync(
            tenant.id,
            request.module_subscriptions ?? [],
            actorUserId,
            cancellationToken);

        await _tenantRegistryStore.SaveChangesAsync(cancellationToken);

        var tenantContext = await _tenantRegistryStore.GetTenantContextAsync(tenant.id, cancellationToken)
            ?? throw new InvalidOperationException("Tenant was provisioned but could not be resolved.");

        if (request.deployment_mode == TenantDeploymentMode.DedicatedDatabase
            && tenantContext.uses_dedicated_database
            && _multiTenancySettings.AutoMigrateDedicatedDatabasesOnSwitch
            && _tenantDataPorter is not null)
        {
            await _tenantDataPorter.EnsureTenantDatabasesMigratedAsync(tenantContext, cancellationToken);
        }

        return tenantContext;
    }

    public Task<TenantContext?> GetTenantAsync(Sfid tenantId, CancellationToken cancellationToken)
        => _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken);

    public async Task<TenantContext> AddSystemSubdomainsAsync(
        Sfid tenantId,
        IReadOnlyList<string> subdomains,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        await EnsureTenantExistsAsync(tenantId, cancellationToken);

        foreach (var host in ExpandSystemHosts(subdomains))
        {
            await _tenantRegistryStore.AddDomainAsync(
                BuildDomain(tenantId, host, TenantDomainKind.SystemSubdomain, isPrimary: false, isSystemOwned: true, actorUserId),
                cancellationToken);
        }

        await _tenantRegistryStore.SaveChangesAsync(cancellationToken);

        return await _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Tenant context could not be refreshed.");
    }

    public async Task<TenantContext> AddCustomDomainsAsync(
        Sfid tenantId,
        IReadOnlyList<string> hosts,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        await EnsureTenantExistsAsync(tenantId, cancellationToken);

        foreach (var host in NormalizeDistinctHosts(hosts))
        {
            await _tenantRegistryStore.AddDomainAsync(
                BuildDomain(tenantId, host, TenantDomainKind.CustomDomain, isPrimary: false, isSystemOwned: false, actorUserId),
                cancellationToken);
        }

        await _tenantRegistryStore.SaveChangesAsync(cancellationToken);

        return await _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Tenant context could not be refreshed.");
    }

    public async Task<TenantContext> MoveToDedicatedAsync(
        Sfid tenantId,
        IReadOnlyList<TenantDatabaseRoute> databaseRoutes,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        var tenant = await EnsureTenantExistsAsync(tenantId, cancellationToken);
        var targetRoutes = BuildRouteDictionary(databaseRoutes);

        if (targetRoutes.Count == 0)
            throw new InvalidOperationException("Dedicated database routes are required.");

        var currentContext = await _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Tenant context could not be resolved.");

        if (_tenantDataPorter is not null)
        {
            await _tenantDataPorter.MigrateAsync(
                new TenantDatabaseMigrationPlan(
                    tenantId,
                    currentContext.deployment_mode,
                    TenantDeploymentMode.DedicatedDatabase,
                    currentContext.database_routes,
                    targetRoutes),
                cancellationToken);
        }

        tenant.deployment_mode = TenantDeploymentMode.DedicatedDatabase;
        tenant.updated_by = NormalizeOptional(actorUserId);
        tenant.updated_at = DateTimeOffset.UtcNow;

        foreach (var route in targetRoutes.Values)
        {
            await _tenantRegistryStore.UpsertDatabaseMappingAsync(
                new TenantDatabaseMappingEntity
                {
                    id = _snowfakeGenerator.Next<Sfid>(),
                    tenant_id = tenantId,
                    database_role = TenantDatabaseRole.Normalize(route.database_role),
                    provider = route.provider,
                    connection_string_name = NormalizeOptional(route.connection_string_name),
                    connection_string = NormalizeOptional(route.connection_string),
                    database_name = NormalizeOptional(route.database_name),
                    enabled = route.enabled,
                    updated_by = NormalizeOptional(actorUserId),
                    updated_at = DateTimeOffset.UtcNow
                },
                cancellationToken);
        }

        await _tenantRegistryStore.SaveChangesAsync(cancellationToken);

        return await _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Tenant context could not be refreshed.");
    }

    public async Task<TenantContext> MoveToSharedAsync(
        Sfid tenantId,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        var tenant = await EnsureTenantExistsAsync(tenantId, cancellationToken);
        var currentContext = await _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Tenant context could not be resolved.");

        if (_tenantDataPorter is not null)
        {
            await _tenantDataPorter.MigrateAsync(
                new TenantDatabaseMigrationPlan(
                    tenantId,
                    currentContext.deployment_mode,
                    TenantDeploymentMode.SharedDatabase,
                    currentContext.database_routes,
                    new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase)),
                cancellationToken);
        }

        tenant.deployment_mode = TenantDeploymentMode.SharedDatabase;
        tenant.updated_by = NormalizeOptional(actorUserId);
        tenant.updated_at = DateTimeOffset.UtcNow;

        await _tenantRegistryStore.RemoveDatabaseMappingsAsync(tenantId, cancellationToken);
        await _tenantRegistryStore.SaveChangesAsync(cancellationToken);

        return await _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Tenant context could not be refreshed.");
    }

    public async Task<TenantContext> SetModuleSubscriptionsAsync(
        Sfid tenantId,
        IReadOnlyList<TenantModuleSubscriptionSelection> moduleSubscriptions,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        await EnsureTenantExistsAsync(tenantId, cancellationToken);

        await ApplyModuleSubscriptionsAsync(
            tenantId,
            moduleSubscriptions,
            actorUserId,
            cancellationToken);

        await _tenantRegistryStore.SaveChangesAsync(cancellationToken);

        return await _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException("Tenant context could not be refreshed.");
    }

    private async Task<TenantEntity> EnsureTenantExistsAsync(Sfid tenantId, CancellationToken cancellationToken)
        => await _tenantRegistryStore.FindTenantAsync(tenantId, cancellationToken)
            ?? throw new InvalidOperationException($"Tenant '{tenantId}' was not found.");

    private async Task ApplyModuleSubscriptionsAsync(
        Sfid tenantId,
        IReadOnlyList<TenantModuleSubscriptionSelection> moduleSubscriptions,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        var timestamp = DateTimeOffset.UtcNow;
        var desiredSubscriptions = BuildDesiredModuleSubscriptions(tenantId, moduleSubscriptions, actorUserId, timestamp);
        var desiredByModuleKey = desiredSubscriptions.ToDictionary(x => x.module_key, StringComparer.OrdinalIgnoreCase);

        var existingSubscriptions = await _tenantRegistryStore.ListModuleSubscriptionsAsync(tenantId, cancellationToken);
        var moduleKeysToRemove = existingSubscriptions
            .Where(existing => !desiredByModuleKey.ContainsKey(existing.module_key))
            .Select(existing => existing.module_key)
            .ToArray();
        if (moduleKeysToRemove.Length > 0)
            await _tenantRegistryStore.RemoveModuleSubscriptionsAsync(tenantId, moduleKeysToRemove, cancellationToken);

        foreach (var moduleSubscription in desiredSubscriptions)
        {
            await _tenantRegistryStore.UpsertModuleSubscriptionAsync(moduleSubscription, cancellationToken);
        }
    }

    private IReadOnlyList<TenantModuleSubscriptionEntity> BuildDesiredModuleSubscriptions(
        Sfid tenantId,
        IReadOnlyList<TenantModuleSubscriptionSelection> moduleSubscriptions,
        string? actorUserId,
        DateTimeOffset timestamp)
    {
        ArgumentNullException.ThrowIfNull(moduleSubscriptions);

        var normalizedSelections = moduleSubscriptions
            .Select(selection => NormalizeModuleSelection(selection))
            .Where(selection => !string.IsNullOrWhiteSpace(selection.module_key))
            .GroupBy(selection => selection.module_key, StringComparer.OrdinalIgnoreCase)
            .Select(static group => group.Last())
            .ToDictionary(selection => selection.module_key, StringComparer.OrdinalIgnoreCase);

        foreach (var selection in normalizedSelections.Values)
        {
            if (!TenantModuleCatalog.IsKnown(selection.module_key))
                throw new InvalidOperationException($"Unknown tenant module '{selection.module_key}'.");

            if (selection.effective_from is not null
                && selection.effective_until is not null
                && selection.effective_from > selection.effective_until)
            {
                throw new InvalidOperationException($"Tenant module '{selection.module_key}' has an invalid effective window.");
            }
        }

        var enabledModuleKeys = TenantModuleCatalog.All
            .Where(static module => module.enabled_by_default)
            .Select(static module => module.module_key)
            .Concat(normalizedSelections.Values.Where(static selection => selection.enabled).Select(static selection => selection.module_key));

        var desiredEnabledModules = TenantModuleCatalog.ExpandWithDependencies(enabledModuleKeys)
            .OrderBy(static moduleKey => moduleKey, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return desiredEnabledModules
            .Select(moduleKey =>
            {
                normalizedSelections.TryGetValue(moduleKey, out var selection);

                return new TenantModuleSubscriptionEntity
                {
                    id = _snowfakeGenerator.Next<Sfid>(),
                    tenant_id = tenantId,
                    module_key = moduleKey,
                    enabled = true,
                    plan_code = NormalizeOptional(selection?.plan_code),
                    effective_from = selection?.effective_from,
                    effective_until = selection?.effective_until,
                    configuration_json = NormalizeOptional(selection?.configuration_json),
                    created_by = NormalizeOptional(actorUserId),
                    updated_by = NormalizeOptional(actorUserId),
                    updated_at = timestamp
                };
            })
            .ToArray();
    }

    private IReadOnlyDictionary<string, TenantDatabaseRoute> BuildRouteDictionary(IEnumerable<TenantDatabaseRoute> databaseRoutes)
        => databaseRoutes
            .Where(x => x.enabled && !string.IsNullOrWhiteSpace(x.database_role))
            .Select(x => x with { database_role = TenantDatabaseRole.Normalize(x.database_role) })
            .Where(x => !string.IsNullOrWhiteSpace(x.database_role))
            .DistinctBy(x => x.database_role, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.database_role, x => x, StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<string> ExpandSystemHosts(IEnumerable<string> subdomains)
    {
        if (_multiTenancySettings.SystemBaseDomains.Length == 0)
            return [];

        var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var subdomain in subdomains.Select(NormalizeSubdomain).Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            foreach (var baseDomain in _multiTenancySettings.SystemBaseDomains.Select(NormalizeHost).Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                hosts.Add($"{subdomain}.{baseDomain}");
            }
        }

        return hosts.ToArray();
    }

    private static IReadOnlyList<string> NormalizeDistinctHosts(IEnumerable<string> hosts)
        => hosts
            .Select(NormalizeHost)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private TenantDomainEntity BuildDomain(
        Sfid tenantId,
        string host,
        TenantDomainKind kind,
        bool isPrimary,
        bool isSystemOwned,
        string? actorUserId)
        => new()
        {
            id = _snowfakeGenerator.Next<Sfid>(),
            tenant_id = tenantId,
            host = host,
            normalized_host = NormalizeHost(host),
            kind = kind,
            is_primary = isPrimary,
            is_verified = true,
            is_system_owned = isSystemOwned,
            created_by = NormalizeOptional(actorUserId)
        };

    private static string NormalizeHost(string? host)
        => string.IsNullOrWhiteSpace(host)
            ? string.Empty
            : host.Trim().TrimEnd('.').ToLowerInvariant();

    private static string NormalizeSubdomain(string? subdomain)
        => string.IsNullOrWhiteSpace(subdomain)
            ? string.Empty
            : subdomain.Trim().Trim('.').ToLowerInvariant();

    private static string NormalizeSlug(string? slug)
        => string.IsNullOrWhiteSpace(slug)
            ? string.Empty
            : slug.Trim().ToLowerInvariant();

    private static TenantModuleSubscriptionSelection NormalizeModuleSelection(TenantModuleSubscriptionSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);

        return selection with
        {
            module_key = TenantModuleCatalog.Normalize(selection.module_key),
            plan_code = NormalizeOptional(selection.plan_code),
            configuration_json = NormalizeOptional(selection.configuration_json)
        };
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
