using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Neza.Entity.Identity;

public class RoleClaim : ITenantOwnedEntity
{
    public int id { get; set; }
    public Sfid tenant_id { get; set; }
    public Sfid role_id { get; set; }
    public string claim_type { get; set; } = default!;
    public string? claim_value { get; set; }
}
