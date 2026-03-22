using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Neza.Entity.Identity;

public class UserClaim : ITenantOwnedEntity
{
    public int id { get; set; }
    public Sfid tenant_id { get; set; }
    public Sfid user_id { get; set; }
    public string claim_type { get; set; } = default!;
    public string? claim_value { get; set; }
}
