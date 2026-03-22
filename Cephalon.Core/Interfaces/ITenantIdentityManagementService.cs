using Cephalon.Core.Multitenancy;
using Snowfake.ix;

namespace Cephalon.Core.Interfaces;

public interface ITenantIdentityManagementService
{
    Task<TenantMembershipSnapshot> UpsertMembershipAsync(UpsertTenantMembershipRequest request, string? actorUserId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantMembershipSnapshot>> ListTenantMembershipsAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantMembershipSnapshot>> ListPlatformUserMembershipsAsync(Sfid platformUserId, CancellationToken cancellationToken);
}
