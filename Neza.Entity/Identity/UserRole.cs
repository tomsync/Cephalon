using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Neza.Entity.Identity;

public class UserRole : ITenantOwnedEntity
{
    public Sfid tenant_id { get; set; }
    public Sfid user_id { get; set; }
    public Sfid role_id { get; set; }
}
