using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Neza.Entity.Users;

public class UserProfile : AuditableEntity, ITenantOwnedEntity
{
    public Sfid tenant_id { get; set; }
    public Sfid user_id { get; private set; }
    public string? bio { get; private set; }

    private UserProfile() { } // EF

    public UserProfile(Sfid userId, string? bio)
    {
        user_id = userId;
        this.bio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();
    }
}
