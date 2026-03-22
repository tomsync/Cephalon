using Cephalon.Core.Multitenancy;
using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Cephalon.Core.Contracts;

public sealed class TenantDomainEntity : AuditableEntity
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
    public string host { get; set; } = default!;
    public string normalized_host { get; set; } = default!;
    public TenantDomainKind kind { get; set; } = TenantDomainKind.SystemSubdomain;
    public bool is_primary { get; set; }
    public bool is_verified { get; set; } = true;
    public bool is_system_owned { get; set; }
}
