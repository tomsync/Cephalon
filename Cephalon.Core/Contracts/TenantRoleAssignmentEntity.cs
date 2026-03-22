using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Cephalon.Core.Contracts;

public sealed class TenantRoleAssignmentEntity : AuditableEntity
{
    public Sfid id { get; set; }
    public Sfid tenant_membership_id { get; set; }
    public Sfid tenant_id { get; set; }
    public Sfid platform_user_id { get; set; }
    public string role_name { get; set; } = default!;
    public string normalized_role_name { get; set; } = default!;
}
