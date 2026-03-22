using Cephalon.Core.Contracts;
using Cephalon.Core.Extensions;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Snowfake.ix;
using System.Collections.ObjectModel;

namespace Cephalon.Core.Infrastructures;

public sealed class EfCoreTenantRegistryStore<TDbContext> : ITenantRegistryStore
    where TDbContext : DbContext
{
    private readonly TDbContext _dbContext;
    private readonly IMemoryCache _memoryCache;
    private readonly TimeSpan _cacheLifetime;
    private long _cacheVersion;

    public EfCoreTenantRegistryStore(
        TDbContext dbContext,
        IMemoryCache memoryCache,
        IOptions<MultiTenancySettings> multiTenancyOptions)
    {
        _dbContext = dbContext;
        _memoryCache = memoryCache;
        _cacheLifetime = TimeSpan.FromSeconds(Math.Max(5, multiTenancyOptions.Value.CacheTtlSeconds));
    }

    public async Task<TenantContext?> ResolveByHostAsync(string host, CancellationToken cancellationToken)
    {
        var normalizedHost = NormalizeHost(host);
        if (string.IsNullOrWhiteSpace(normalizedHost))
            return null;

        var cacheKey = BuildCacheKey("host", normalizedHost);
        return await _memoryCache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheLifetime;

            var domain = await _dbContext.Set<TenantDomainEntity>()
                .AsNoTracking()
                .Where(x => x.normalized_host == normalizedHost && x.is_verified)
                .OrderByDescending(x => x.is_primary)
                .Select(x => new
                {
                    x.tenant_id,
                    x.host,
                    x.is_system_owned
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (domain is null)
                return null;

            return await BuildTenantContextAsync(domain.tenant_id, domain.host, domain.is_system_owned, cancellationToken);
        });
    }

    public async Task<TenantContext?> GetTenantContextAsync(Sfid tenantId, CancellationToken cancellationToken)
    {
        var cacheKey = BuildCacheKey("tenant", tenantId.ToString());
        return await _memoryCache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheLifetime;
            return await BuildTenantContextAsync(tenantId, matchedHost: null, isSystemOwnedDomain: false, cancellationToken);
        });
    }

    public async Task<IReadOnlyList<TenantContext>> ListDedicatedTenantsAsync(CancellationToken cancellationToken)
    {
        var cacheKey = BuildCacheKey("dedicated", "all");
        return await _memoryCache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheLifetime;

            var tenantIds = await _dbContext.Set<TenantEntity>()
                .AsNoTracking()
                .Where(x => x.enabled && x.deployment_mode == TenantDeploymentMode.DedicatedDatabase)
                .Select(x => x.id)
                .ToListAsync(cancellationToken);

            var contexts = new List<TenantContext>(tenantIds.Count);
            foreach (var tenantId in tenantIds)
            {
                var tenantContext = await BuildTenantContextAsync(tenantId, matchedHost: null, isSystemOwnedDomain: false, cancellationToken);
                if (tenantContext is not null && tenantContext.uses_dedicated_database)
                    contexts.Add(tenantContext);
            }

            return (IReadOnlyList<TenantContext>)contexts;
        }) ?? [];
    }

    public Task<PlatformUserEntity?> FindPlatformUserAsync(Sfid platformUserId, CancellationToken cancellationToken)
        => _dbContext.Set<PlatformUserEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.id == platformUserId, cancellationToken);

    public Task<PlatformUserEntity?> FindPlatformUserByEmailAsync(string email, CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalizedEmail))
            return Task.FromResult<PlatformUserEntity?>(null);

        return _dbContext.Set<PlatformUserEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.normalized_primary_email == normalizedEmail, cancellationToken);
    }

    public Task<PlatformUserEntity?> FindPlatformUserByUserNameAsync(string userName, CancellationToken cancellationToken)
    {
        var normalizedUserName = NormalizeKey(userName);
        if (string.IsNullOrWhiteSpace(normalizedUserName))
            return Task.FromResult<PlatformUserEntity?>(null);

        return _dbContext.Set<PlatformUserEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.normalized_user_name == normalizedUserName, cancellationToken);
    }

    public async Task<IReadOnlyList<PlatformUserEntity>> ListPlatformUsersAsync(IReadOnlyCollection<Sfid> platformUserIds, CancellationToken cancellationToken)
    {
        if (platformUserIds.Count == 0)
            return [];

        return await _dbContext.Set<PlatformUserEntity>()
            .AsNoTracking()
            .Where(x => platformUserIds.Contains(x.id))
            .OrderBy(x => x.display_name)
            .ToListAsync(cancellationToken);
    }

    public Task<TenantEntity?> FindTenantAsync(Sfid tenantId, CancellationToken cancellationToken)
        => _dbContext.Set<TenantEntity>()
            .FirstOrDefaultAsync(x => x.id == tenantId, cancellationToken);

    public Task<TenantEntity?> FindTenantBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        var normalizedSlug = NormalizeSlug(slug);
        return _dbContext.Set<TenantEntity>()
            .FirstOrDefaultAsync(x => x.normalized_slug == normalizedSlug, cancellationToken);
    }

    public Task<TenantMembershipEntity?> FindTenantMembershipAsync(Sfid tenantId, Sfid platformUserId, CancellationToken cancellationToken)
        => _dbContext.Set<TenantMembershipEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.tenant_id == tenantId && x.platform_user_id == platformUserId, cancellationToken);

    public async Task<IReadOnlyList<TenantMembershipEntity>> ListTenantMembershipsAsync(Sfid tenantId, CancellationToken cancellationToken)
        => await _dbContext.Set<TenantMembershipEntity>()
            .AsNoTracking()
            .Where(x => x.tenant_id == tenantId)
            .OrderByDescending(x => x.is_owner)
            .ThenBy(x => x.created_at)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TenantMembershipEntity>> ListUserMembershipsAsync(Sfid platformUserId, CancellationToken cancellationToken)
        => await _dbContext.Set<TenantMembershipEntity>()
            .AsNoTracking()
            .Where(x => x.platform_user_id == platformUserId)
            .OrderByDescending(x => x.last_seen_at)
            .ThenByDescending(x => x.joined_at)
            .ThenBy(x => x.tenant_id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TenantDomainEntity>> ListDomainsAsync(Sfid tenantId, CancellationToken cancellationToken)
        => await _dbContext.Set<TenantDomainEntity>()
            .Where(x => x.tenant_id == tenantId)
            .OrderByDescending(x => x.is_primary)
            .ThenBy(x => x.normalized_host)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TenantDatabaseMappingEntity>> ListDatabaseMappingsAsync(Sfid tenantId, CancellationToken cancellationToken)
        => await _dbContext.Set<TenantDatabaseMappingEntity>()
            .Where(x => x.tenant_id == tenantId)
            .OrderBy(x => x.database_role)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TenantModuleSubscriptionEntity>> ListModuleSubscriptionsAsync(Sfid tenantId, CancellationToken cancellationToken)
        => await _dbContext.Set<TenantModuleSubscriptionEntity>()
            .Where(x => x.tenant_id == tenantId)
            .OrderBy(x => x.module_key)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TenantRoleAssignmentEntity>> ListRoleAssignmentsAsync(IReadOnlyCollection<Sfid> tenantMembershipIds, CancellationToken cancellationToken)
    {
        if (tenantMembershipIds.Count == 0)
            return [];

        return await _dbContext.Set<TenantRoleAssignmentEntity>()
            .AsNoTracking()
            .Where(x => tenantMembershipIds.Contains(x.tenant_membership_id))
            .OrderBy(x => x.role_name)
            .ToListAsync(cancellationToken);
    }

    public Task AddTenantAsync(TenantEntity tenant, CancellationToken cancellationToken)
    {
        _dbContext.Set<TenantEntity>().Add(tenant);
        return Task.CompletedTask;
    }

    public Task AddDomainAsync(TenantDomainEntity tenantDomain, CancellationToken cancellationToken)
    {
        _dbContext.Set<TenantDomainEntity>().Add(tenantDomain);
        return Task.CompletedTask;
    }

    public async Task UpsertPlatformUserAsync(PlatformUserEntity platformUser, CancellationToken cancellationToken)
    {
        await _dbContext.Set<PlatformUserEntity>().UpsertAsync(
            x => x.id == platformUser.id,
            create: () => platformUser,
            update: existing =>
            {
                existing.primary_email = platformUser.primary_email;
                existing.normalized_primary_email = platformUser.normalized_primary_email;
                existing.user_name = platformUser.user_name;
                existing.normalized_user_name = platformUser.normalized_user_name;
                existing.display_name = platformUser.display_name;
                existing.phone_number = platformUser.phone_number;
                existing.default_tenant_id = platformUser.default_tenant_id;
                existing.enabled = platformUser.enabled;
                existing.last_signed_in_at = platformUser.last_signed_in_at;
                existing.updated_by = platformUser.updated_by;
                existing.updated_at = platformUser.updated_at;
            },
            setBasedUpdateExpression: calls => calls
                .SetProperty(x => x.primary_email, platformUser.primary_email)
                .SetProperty(x => x.normalized_primary_email, platformUser.normalized_primary_email)
                .SetProperty(x => x.user_name, platformUser.user_name)
                .SetProperty(x => x.normalized_user_name, platformUser.normalized_user_name)
                .SetProperty(x => x.display_name, platformUser.display_name)
                .SetProperty(x => x.phone_number, platformUser.phone_number)
                .SetProperty(x => x.default_tenant_id, platformUser.default_tenant_id)
                .SetProperty(x => x.enabled, platformUser.enabled)
                .SetProperty(x => x.last_signed_in_at, platformUser.last_signed_in_at)
                .SetProperty(x => x.updated_by, platformUser.updated_by)
                .SetProperty(x => x.updated_at, platformUser.updated_at),
            cancellationToken: cancellationToken);
    }

    public async Task UpsertTenantMembershipAsync(TenantMembershipEntity tenantMembership, CancellationToken cancellationToken)
    {
        await _dbContext.Set<TenantMembershipEntity>().UpsertAsync(
            x => x.tenant_id == tenantMembership.tenant_id
                && x.platform_user_id == tenantMembership.platform_user_id,
            create: () => tenantMembership,
            update: existing =>
            {
                existing.tenant_user_id = tenantMembership.tenant_user_id;
                existing.status = tenantMembership.status;
                existing.is_owner = tenantMembership.is_owner;
                existing.joined_at = tenantMembership.joined_at;
                existing.last_seen_at = tenantMembership.last_seen_at;
                existing.updated_by = tenantMembership.updated_by;
                existing.updated_at = tenantMembership.updated_at;
            },
            setBasedUpdateExpression: calls => calls
                .SetProperty(x => x.tenant_user_id, tenantMembership.tenant_user_id)
                .SetProperty(x => x.status, tenantMembership.status)
                .SetProperty(x => x.is_owner, tenantMembership.is_owner)
                .SetProperty(x => x.joined_at, tenantMembership.joined_at)
                .SetProperty(x => x.last_seen_at, tenantMembership.last_seen_at)
                .SetProperty(x => x.updated_by, tenantMembership.updated_by)
                .SetProperty(x => x.updated_at, tenantMembership.updated_at),
            cancellationToken: cancellationToken);
    }

    public async Task RemoveDomainAsync(Sfid domainId, CancellationToken cancellationToken)
    {
        var entity = await _dbContext.Set<TenantDomainEntity>().FirstOrDefaultAsync(x => x.id == domainId, cancellationToken);
        if (entity is not null)
            _dbContext.Set<TenantDomainEntity>().Remove(entity);
    }

    public async Task UpsertDatabaseMappingAsync(TenantDatabaseMappingEntity databaseMapping, CancellationToken cancellationToken)
    {
        await _dbContext.Set<TenantDatabaseMappingEntity>().UpsertAsync(
            x => x.tenant_id == databaseMapping.tenant_id
                && x.database_role == databaseMapping.database_role,
            create: () => databaseMapping,
            update: existing =>
            {
                existing.provider = databaseMapping.provider;
                existing.connection_string_name = databaseMapping.connection_string_name;
                existing.connection_string = databaseMapping.connection_string;
                existing.database_name = databaseMapping.database_name;
                existing.enabled = databaseMapping.enabled;
            },
            setBasedUpdateExpression: calls => calls
                .SetProperty(x => x.provider, databaseMapping.provider)
                .SetProperty(x => x.connection_string_name, databaseMapping.connection_string_name)
                .SetProperty(x => x.connection_string, databaseMapping.connection_string)
                .SetProperty(x => x.database_name, databaseMapping.database_name)
                .SetProperty(x => x.enabled, databaseMapping.enabled),
            cancellationToken: cancellationToken);
    }

    public async Task UpsertModuleSubscriptionAsync(TenantModuleSubscriptionEntity moduleSubscription, CancellationToken cancellationToken)
    {
        await _dbContext.Set<TenantModuleSubscriptionEntity>().UpsertAsync(
            x => x.tenant_id == moduleSubscription.tenant_id
                && x.module_key == moduleSubscription.module_key,
            create: () => moduleSubscription,
            update: existing =>
            {
                existing.enabled = moduleSubscription.enabled;
                existing.plan_code = moduleSubscription.plan_code;
                existing.effective_from = moduleSubscription.effective_from;
                existing.effective_until = moduleSubscription.effective_until;
                existing.configuration_json = moduleSubscription.configuration_json;
                existing.updated_by = moduleSubscription.updated_by;
                existing.updated_at = moduleSubscription.updated_at;
            },
            setBasedUpdateExpression: calls => calls
                .SetProperty(x => x.enabled, moduleSubscription.enabled)
                .SetProperty(x => x.plan_code, moduleSubscription.plan_code)
                .SetProperty(x => x.effective_from, moduleSubscription.effective_from)
                .SetProperty(x => x.effective_until, moduleSubscription.effective_until)
                .SetProperty(x => x.configuration_json, moduleSubscription.configuration_json)
                .SetProperty(x => x.updated_by, moduleSubscription.updated_by)
                .SetProperty(x => x.updated_at, moduleSubscription.updated_at),
            cancellationToken: cancellationToken);
    }

    public async Task RemoveDatabaseMappingsAsync(Sfid tenantId, CancellationToken cancellationToken)
    {
        var entities = await _dbContext.Set<TenantDatabaseMappingEntity>()
            .Where(x => x.tenant_id == tenantId)
            .ToListAsync(cancellationToken);

        if (entities.Count > 0)
            _dbContext.Set<TenantDatabaseMappingEntity>().RemoveRange(entities);
    }

    public async Task RemoveModuleSubscriptionsAsync(Sfid tenantId, IReadOnlyCollection<string> moduleKeys, CancellationToken cancellationToken)
    {
        if (moduleKeys.Count == 0)
            return;

        var normalizedModuleKeys = moduleKeys
            .Where(static moduleKey => !string.IsNullOrWhiteSpace(moduleKey))
            .Select(static moduleKey => moduleKey.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (normalizedModuleKeys.Length == 0)
            return;

        var entities = await _dbContext.Set<TenantModuleSubscriptionEntity>()
            .Where(x => x.tenant_id == tenantId && normalizedModuleKeys.Contains(x.module_key))
            .ToListAsync(cancellationToken);

        if (entities.Count > 0)
            _dbContext.Set<TenantModuleSubscriptionEntity>().RemoveRange(entities);
    }

    public async Task ReplaceRoleAssignmentsAsync(
        Sfid tenantMembershipId,
        Sfid tenantId,
        Sfid platformUserId,
        IReadOnlyCollection<string> roleNames,
        string? actorUserId,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken)
    {
        var normalizedRoles = roleNames
            .Where(static roleName => !string.IsNullOrWhiteSpace(roleName))
            .Select(roleName => new
            {
                role_name = roleName.Trim(),
                normalized_role_name = NormalizeKey(roleName)
            })
            .DistinctBy(static x => x.normalized_role_name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var existingAssignments = await _dbContext.Set<TenantRoleAssignmentEntity>()
            .Where(x => x.tenant_membership_id == tenantMembershipId)
            .ToListAsync(cancellationToken);

        var desiredRoleLookup = normalizedRoles.ToDictionary(
            static x => x.normalized_role_name,
            static x => x.role_name,
            StringComparer.OrdinalIgnoreCase);

        var assignmentsToRemove = existingAssignments
            .Where(x => !desiredRoleLookup.ContainsKey(x.normalized_role_name))
            .ToArray();
        if (assignmentsToRemove.Length > 0)
            _dbContext.Set<TenantRoleAssignmentEntity>().RemoveRange(assignmentsToRemove);

        foreach (var existingAssignment in existingAssignments)
        {
            if (!desiredRoleLookup.TryGetValue(existingAssignment.normalized_role_name, out var desiredRoleName))
                continue;

            if (!string.Equals(existingAssignment.role_name, desiredRoleName, StringComparison.Ordinal))
            {
                existingAssignment.role_name = desiredRoleName;
                existingAssignment.updated_by = actorUserId;
                existingAssignment.updated_at = timestamp;
            }
        }

        var existingRoleKeys = existingAssignments
            .Select(x => x.normalized_role_name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var assignmentsToAdd = normalizedRoles
            .Where(x => !existingRoleKeys.Contains(x.normalized_role_name))
            .Select(x => new TenantRoleAssignmentEntity
            {
                id = default,
                tenant_membership_id = tenantMembershipId,
                tenant_id = tenantId,
                platform_user_id = platformUserId,
                role_name = x.role_name,
                normalized_role_name = x.normalized_role_name,
                created_at = timestamp,
                created_by = actorUserId
            })
            .ToArray();

        if (assignmentsToAdd.Length > 0)
            _dbContext.Set<TenantRoleAssignmentEntity>().AddRange(assignmentsToAdd);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCache();
    }

    private async Task<TenantContext?> BuildTenantContextAsync(
        Sfid tenantId,
        string? matchedHost,
        bool isSystemOwnedDomain,
        CancellationToken cancellationToken)
    {
        var tenant = await _dbContext.Set<TenantEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.id == tenantId && x.enabled, cancellationToken);

        if (tenant is null)
            return null;

        var databaseMappings = await _dbContext.Set<TenantDatabaseMappingEntity>()
            .AsNoTracking()
            .Where(x => x.tenant_id == tenantId && x.enabled)
            .OrderBy(x => x.database_role)
            .ToListAsync(cancellationToken);

        var databaseRoutes = new ReadOnlyDictionary<string, TenantDatabaseRoute>(
            databaseMappings.ToDictionary(
                x => x.database_role,
                x => new TenantDatabaseRoute(
                    x.database_role,
                    x.provider,
                    x.connection_string_name,
                    x.connection_string,
                    x.database_name,
                    x.enabled),
                StringComparer.OrdinalIgnoreCase));

        return new TenantContext(
            enabled: true,
            resolved: true,
            tenant_id: tenant.id,
            slug: tenant.slug,
            normalized_slug: tenant.normalized_slug,
            display_name: tenant.name,
            owner_user_id: tenant.owner_user_id,
            matched_host: matchedHost,
            is_system_owned_domain: isSystemOwnedDomain,
            deployment_mode: tenant.deployment_mode,
            database_routes: databaseRoutes);
    }

    private string BuildCacheKey(string prefix, string key)
        => $"tenant-registry:{Interlocked.Read(ref _cacheVersion)}:{prefix}:{key}";

    private void InvalidateCache()
        => Interlocked.Increment(ref _cacheVersion);

    private static string NormalizeHost(string? host)
        => string.IsNullOrWhiteSpace(host)
            ? string.Empty
            : host.Trim().TrimEnd('.').ToLowerInvariant();

    private static string NormalizeSlug(string? slug)
        => string.IsNullOrWhiteSpace(slug)
            ? string.Empty
            : slug.Trim().ToLowerInvariant();

    private static string NormalizeEmail(string? email)
        => string.IsNullOrWhiteSpace(email)
            ? string.Empty
            : email.Trim().ToLowerInvariant();

    private static string NormalizeKey(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToUpperInvariant();
}
