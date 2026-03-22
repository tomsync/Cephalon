using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Neza.Entity.Identity;

public class UserLogin : ITenantOwnedEntity
{
    public Sfid tenant_id { get; set; }
    public string login_provider { get; set; } = default!;
    public string provider_key { get; set; } = default!;
    public string? provider_display_name { get; set; }
    public Sfid user_id { get; set; }
}
