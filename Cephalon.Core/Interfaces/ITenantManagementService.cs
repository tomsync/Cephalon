using Cephalon.Core.Multitenancy;
using Snowfake.ix;

namespace Cephalon.Core.Interfaces;

public interface ITenantManagementService
{
    Task<TenantContext> ProvisionTenantAsync(TenantProvisioningRequest request, string? actorUserId, CancellationToken cancellationToken);
    Task<TenantContext?> GetTenantAsync(Sfid tenantId, CancellationToken cancellationToken);
    Task<TenantContext> AddSystemSubdomainsAsync(Sfid tenantId, IReadOnlyList<string> subdomains, string? actorUserId, CancellationToken cancellationToken);
    Task<TenantContext> AddCustomDomainsAsync(Sfid tenantId, IReadOnlyList<string> hosts, string? actorUserId, CancellationToken cancellationToken);
    Task<TenantContext> MoveToDedicatedAsync(Sfid tenantId, IReadOnlyList<TenantDatabaseRoute> databaseRoutes, string? actorUserId, CancellationToken cancellationToken);
    Task<TenantContext> MoveToSharedAsync(Sfid tenantId, string? actorUserId, CancellationToken cancellationToken);
    Task<TenantContext> SetModuleSubscriptionsAsync(Sfid tenantId, IReadOnlyList<TenantModuleSubscriptionSelection> moduleSubscriptions, string? actorUserId, CancellationToken cancellationToken);
}
