using Cephalon.Core.Contracts;
using Microsoft.EntityFrameworkCore;
using Snowfake.ix;

namespace Neza.Infrastructure.Multitenancy;

internal static class NezaTenantMigrationSupport
{
    public static string[] BuildTenantIdCandidates(Sfid tenantId)
        => [tenantId.ToString()];

    public static IQueryable<OutboxMessageEntity> FilterOutboxByTenant(
        IQueryable<OutboxMessageEntity> query,
        Sfid tenantId)
    {
        var tenantIdCandidates = BuildTenantIdCandidates(tenantId);
        return query.Where(message => message.TenantId != null && tenantIdCandidates.Contains(message.TenantId));
    }
}
