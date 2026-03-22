using Cephalon.Core.Multitenancy;
using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Cephalon.Core.Contracts;

public sealed class TenantEntity : AuditableEntity
{
    public Sfid id { get; set; }
    public string name { get; set; } = default!;
    public string slug { get; set; } = default!;
    public string normalized_slug { get; set; } = default!;
    public string? owner_user_id { get; set; }
    public string? tier { get; set; }
    public TenantDeploymentMode deployment_mode { get; set; } = TenantDeploymentMode.SharedDatabase;
    public bool enabled { get; set; } = true;
}
