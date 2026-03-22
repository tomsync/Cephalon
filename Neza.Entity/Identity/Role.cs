using Cephalon.Extensions;
using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Neza.Entity.Identity;

public class Role : AuditableEntity, ITenantOwnedEntity
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
    public string name { get; set; } = default!;
    public string normalized_name { get; set; } = default!;
    public string concurrency_stamp { get; set; } = GuidGenerator.NewString("N");

    private Role() { } // EF

    public Role(Sfid id, string name)
    {
        this.id = id;
        this.name = name.Trim();
        normalized_name = this.name.ToUpperInvariant();
    }
}
