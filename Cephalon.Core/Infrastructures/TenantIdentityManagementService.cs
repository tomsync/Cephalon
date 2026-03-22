using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using Snowfake.ix;
using Snowfake.ix.Abstractions;

namespace Cephalon.Core.Infrastructures;

public sealed class TenantIdentityManagementService : ITenantIdentityManagementService
{
    private const string AdminRoleName = "admin";
    private readonly ISfidGenerator _snowfakeGenerator;
    private readonly ITenantRegistryStore _tenantRegistryStore;
    private readonly TimeProvider _timeProvider;

    public TenantIdentityManagementService(
        ISfidGenerator snowfakeGenerator,
        ITenantRegistryStore tenantRegistryStore,
        TimeProvider timeProvider)
    {
        _snowfakeGenerator = snowfakeGenerator;
        _tenantRegistryStore = tenantRegistryStore;
        _timeProvider = timeProvider;
    }

    public async Task<TenantMembershipSnapshot> UpsertMembershipAsync(
        UpsertTenantMembershipRequest request,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        var tenant = await _tenantRegistryStore.FindTenantAsync(request.tenant_id, cancellationToken)
            ?? throw new InvalidOperationException($"Tenant '{request.tenant_id}' was not found.");

        var normalizedRequest = NormalizeRequest(request);
        var resolvedPlatformUser = await ResolvePlatformUserAsync(normalizedRequest, cancellationToken);
        var timestamp = _timeProvider.GetUtcNow();

        var platformUser = resolvedPlatformUser ?? new PlatformUserEntity
        {
            id = _snowfakeGenerator.Next<Sfid>(),
            created_at = timestamp,
            created_by = actorUserId
        };

        platformUser.primary_email = normalizedRequest.email;
        platformUser.normalized_primary_email = NormalizeEmail(normalizedRequest.email);
        platformUser.user_name = normalizedRequest.user_name;
        platformUser.normalized_user_name = NormalizeKey(normalizedRequest.user_name);
        platformUser.display_name = normalizedRequest.display_name;
        platformUser.phone_number = normalizedRequest.phone_number;
        platformUser.enabled = platformUser.enabled || normalizedRequest.status != TenantMembershipStatus.Removed;
        platformUser.default_tenant_id = normalizedRequest.is_default_tenant
            ? normalizedRequest.tenant_id
            : platformUser.default_tenant_id ?? normalizedRequest.tenant_id;
        platformUser.updated_at = timestamp;
        platformUser.updated_by = actorUserId;

        await _tenantRegistryStore.UpsertPlatformUserAsync(platformUser, cancellationToken);

        var existingMembership = await _tenantRegistryStore.FindTenantMembershipAsync(
            normalizedRequest.tenant_id,
            platformUser.id,
            cancellationToken);

        var tenantMembership = existingMembership ?? new TenantMembershipEntity
        {
            id = _snowfakeGenerator.Next<Sfid>(),
            tenant_id = normalizedRequest.tenant_id,
            platform_user_id = platformUser.id,
            created_at = timestamp,
            created_by = actorUserId
        };

        tenantMembership.tenant_user_id = normalizedRequest.tenant_user_id ?? tenantMembership.tenant_user_id;
        tenantMembership.status = normalizedRequest.status;
        tenantMembership.is_owner = normalizedRequest.is_owner || tenantMembership.is_owner;
        tenantMembership.joined_at = tenantMembership.joined_at
            ?? (normalizedRequest.status == TenantMembershipStatus.Active ? timestamp : null);
        tenantMembership.last_seen_at = normalizedRequest.status == TenantMembershipStatus.Active
            && !string.IsNullOrWhiteSpace(tenantMembership.tenant_user_id)
                ? timestamp
                : tenantMembership.last_seen_at;
        tenantMembership.updated_at = timestamp;
        tenantMembership.updated_by = actorUserId;

        if (tenantMembership.last_seen_at.HasValue)
            platformUser.last_signed_in_at = tenantMembership.last_seen_at;

        if (normalizedRequest.is_owner)
        {
            tenant.owner_user_id = platformUser.id.ToString();
            tenant.updated_at = timestamp;
            tenant.updated_by = actorUserId;
        }

        await _tenantRegistryStore.UpsertPlatformUserAsync(platformUser, cancellationToken);
        await _tenantRegistryStore.UpsertTenantMembershipAsync(tenantMembership, cancellationToken);
        await _tenantRegistryStore.ReplaceRoleAssignmentsAsync(
            tenantMembership.id,
            tenantMembership.tenant_id,
            tenantMembership.platform_user_id,
            normalizedRequest.role_names ?? [],
            actorUserId,
            timestamp,
            cancellationToken);
        await _tenantRegistryStore.SaveChangesAsync(cancellationToken);

        var snapshots = await BuildSnapshotsAsync([tenantMembership], includeTenantMetadata: true, cancellationToken);
        return snapshots[0];
    }

    public async Task<IReadOnlyList<TenantMembershipSnapshot>> ListTenantMembershipsAsync(Sfid tenantId, CancellationToken cancellationToken)
    {
        var memberships = await _tenantRegistryStore.ListTenantMembershipsAsync(tenantId, cancellationToken);
        var snapshots = await BuildSnapshotsAsync(memberships, includeTenantMetadata: true, cancellationToken);

        return snapshots
            .OrderByDescending(static snapshot => snapshot.is_owner)
            .ThenBy(static snapshot => snapshot.display_name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<IReadOnlyList<TenantMembershipSnapshot>> ListPlatformUserMembershipsAsync(Sfid platformUserId, CancellationToken cancellationToken)
    {
        var memberships = await _tenantRegistryStore.ListUserMembershipsAsync(platformUserId, cancellationToken);
        var snapshots = await BuildSnapshotsAsync(memberships, includeTenantMetadata: true, cancellationToken);

        return snapshots
            .OrderByDescending(static snapshot => snapshot.is_default_tenant)
            .ThenBy(static snapshot => snapshot.tenant_display_name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static snapshot => snapshot.tenant_slug, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private async Task<PlatformUserEntity?> ResolvePlatformUserAsync(
        UpsertTenantMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var candidates = new List<PlatformUserEntity>(capacity: 3);

        if (request.platform_user_id.HasValue)
        {
            var platformUser = await _tenantRegistryStore.FindPlatformUserAsync(request.platform_user_id.Value, cancellationToken)
                ?? throw new InvalidOperationException($"Platform user '{request.platform_user_id}' was not found.");
            candidates.Add(platformUser);
        }

        var byEmail = await _tenantRegistryStore.FindPlatformUserByEmailAsync(request.email, cancellationToken);
        if (byEmail is not null)
            candidates.Add(byEmail);

        if (!string.IsNullOrWhiteSpace(request.user_name))
        {
            var byUserName = await _tenantRegistryStore.FindPlatformUserByUserNameAsync(request.user_name, cancellationToken);
            if (byUserName is not null)
                candidates.Add(byUserName);
        }

        var distinctCandidates = candidates
            .GroupBy(static candidate => candidate.id)
            .Select(static group => group.First())
            .ToArray();

        return distinctCandidates.Length switch
        {
            0 => null,
            1 => distinctCandidates[0],
            _ => throw new InvalidOperationException("The supplied email or user name matches multiple platform users.")
        };
    }

    private async Task<TenantMembershipSnapshot[]> BuildSnapshotsAsync(
        IReadOnlyList<TenantMembershipEntity> memberships,
        bool includeTenantMetadata,
        CancellationToken cancellationToken)
    {
        if (memberships.Count == 0)
            return [];

        var platformUsers = await _tenantRegistryStore.ListPlatformUsersAsync(
            memberships.Select(static membership => membership.platform_user_id).Distinct().ToArray(),
            cancellationToken);
        var platformUsersById = platformUsers.ToDictionary(static user => user.id);

        var roleAssignments = await _tenantRegistryStore.ListRoleAssignmentsAsync(
            memberships.Select(static membership => membership.id).Distinct().ToArray(),
            cancellationToken);
        var roleAssignmentsByMembershipId = roleAssignments
            .GroupBy(static assignment => assignment.tenant_membership_id)
            .ToDictionary(
                static group => group.Key,
                static group => (IReadOnlyList<string>)group
                    .OrderBy(static assignment => assignment.role_name, StringComparer.OrdinalIgnoreCase)
                    .Select(static assignment => assignment.role_name)
                    .ToArray());

        Dictionary<Sfid, TenantContext?> tenantContextsById = new();
        if (includeTenantMetadata)
        {
            foreach (var tenantId in memberships.Select(static membership => membership.tenant_id).Distinct())
            {
                tenantContextsById[tenantId] = await _tenantRegistryStore.GetTenantContextAsync(tenantId, cancellationToken);
            }
        }

        return memberships
            .Select(membership =>
            {
                if (!platformUsersById.TryGetValue(membership.platform_user_id, out var platformUser))
                    throw new InvalidOperationException($"Platform user '{membership.platform_user_id}' was not found for membership '{membership.id}'.");

                tenantContextsById.TryGetValue(membership.tenant_id, out var tenantContext);

                return new TenantMembershipSnapshot(
                    membership.id,
                    membership.tenant_id,
                    tenantContext?.slug,
                    tenantContext?.display_name,
                    platformUser.id,
                    platformUser.primary_email,
                    platformUser.user_name,
                    platformUser.display_name,
                    platformUser.phone_number,
                    membership.tenant_user_id,
                    membership.status,
                    membership.is_owner,
                    platformUser.default_tenant_id.HasValue && platformUser.default_tenant_id.Value == membership.tenant_id,
                    roleAssignmentsByMembershipId.TryGetValue(membership.id, out var roleNames) ? roleNames : []);
            })
            .ToArray();
    }

    private static UpsertTenantMembershipRequest NormalizeRequest(UpsertTenantMembershipRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.email))
            throw new InvalidOperationException("Membership email is required.");

        if (string.IsNullOrWhiteSpace(request.display_name))
            throw new InvalidOperationException("Membership display name is required.");

        if (request.is_owner && request.status == TenantMembershipStatus.Removed)
            throw new InvalidOperationException("Tenant owner membership cannot be marked as removed.");

        var normalizedRoleNames = request.role_names?
            .Where(static roleName => !string.IsNullOrWhiteSpace(roleName))
            .Select(static roleName => roleName.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (request.is_owner
            && normalizedRoleNames is not null
            && !normalizedRoleNames.Contains(AdminRoleName, StringComparer.OrdinalIgnoreCase))
        {
            normalizedRoleNames.Add(AdminRoleName);
        }

        if (request.is_owner && normalizedRoleNames is null)
            normalizedRoleNames = [AdminRoleName];

        return request with
        {
            email = request.email.Trim().ToLowerInvariant(),
            user_name = NormalizeOptional(request.user_name),
            display_name = request.display_name.Trim(),
            phone_number = NormalizeOptional(request.phone_number),
            tenant_user_id = NormalizeOptional(request.tenant_user_id),
            role_names = normalizedRoleNames?.ToArray()
        };
    }

    private static string NormalizeEmail(string? email)
        => string.IsNullOrWhiteSpace(email)
            ? string.Empty
            : email.Trim().ToLowerInvariant();

    private static string? NormalizeKey(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim().ToUpperInvariant();

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
}
