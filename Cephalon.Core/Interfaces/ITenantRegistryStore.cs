using Cephalon.Core.Contracts;
using Cephalon.Core.Multitenancy;
using Snowfake.ix;

namespace Cephalon.Core.Interfaces;

public interface ITenantRegistryStore
{
    Task<TenantContext?> ResolveByHostAsync(string host, CancellationToken cancellationToken);
    Task<TenantContext?> GetTenantContextAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantContext>> ListDedicatedTenantsAsync(CancellationToken cancellationToken);
    Task<PlatformUserEntity?> FindPlatformUserAsync(Sfid platformUserId, CancellationToken cancellationToken);
    Task<PlatformUserEntity?> FindPlatformUserByEmailAsync(string email, CancellationToken cancellationToken);
    Task<PlatformUserEntity?> FindPlatformUserByUserNameAsync(string userName, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlatformUserEntity>> ListPlatformUsersAsync(IReadOnlyCollection<Sfid> platformUserIds, CancellationToken cancellationToken);
    Task<TenantEntity?> FindTenantAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task<TenantEntity?> FindTenantBySlugAsync(string slug, CancellationToken cancellationToken);
    Task<TenantMembershipEntity?> FindTenantMembershipAsync(Sfid tenantId, Sfid platformUserId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantMembershipEntity>> ListTenantMembershipsAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantMembershipEntity>> ListUserMembershipsAsync(Sfid platformUserId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantDomainEntity>> ListDomainsAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantDatabaseMappingEntity>> ListDatabaseMappingsAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantModuleSubscriptionEntity>> ListModuleSubscriptionsAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantRoleAssignmentEntity>> ListRoleAssignmentsAsync(IReadOnlyCollection<Sfid> tenantMembershipIds, CancellationToken cancellationToken);
    Task AddTenantAsync(TenantEntity tenant, CancellationToken cancellationToken);
    Task AddDomainAsync(TenantDomainEntity tenantDomain, CancellationToken cancellationToken);
    Task UpsertPlatformUserAsync(PlatformUserEntity platformUser, CancellationToken cancellationToken);
    Task UpsertTenantMembershipAsync(TenantMembershipEntity tenantMembership, CancellationToken cancellationToken);
    Task RemoveDomainAsync(Sfid domainId, CancellationToken cancellationToken);
    Task UpsertDatabaseMappingAsync(TenantDatabaseMappingEntity databaseMapping, CancellationToken cancellationToken);
    Task UpsertModuleSubscriptionAsync(TenantModuleSubscriptionEntity moduleSubscription, CancellationToken cancellationToken);
    Task RemoveDatabaseMappingsAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task RemoveModuleSubscriptionsAsync(Sfid tenantId, IReadOnlyCollection<string> moduleKeys, CancellationToken cancellationToken);
    Task ReplaceRoleAssignmentsAsync(
        Sfid tenantMembershipId,
        Sfid tenantId,
        Sfid platformUserId,
        IReadOnlyCollection<string> roleNames,
        string? actorUserId,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
