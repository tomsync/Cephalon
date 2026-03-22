using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Cephalon.Core.Contracts;

public sealed class TenantMembershipEntity : AuditableEntity
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
    public Sfid platform_user_id { get; set; }
    public string? tenant_user_id { get; set; }
    public TenantMembershipStatus status { get; set; } = TenantMembershipStatus.Active;
    public bool is_owner { get; set; }
    public DateTimeOffset? joined_at { get; set; }
    public DateTimeOffset? last_seen_at { get; set; }
}
