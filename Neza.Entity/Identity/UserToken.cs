using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Neza.Entity.Identity;

public class UserToken : ITenantOwnedEntity
{
    public Sfid tenant_id { get; set; }
    public Sfid user_id { get; set; }
    public string login_provider { get; set; } = default!;
    public string name { get; set; } = default!;
    public string? value { get; set; }
}
