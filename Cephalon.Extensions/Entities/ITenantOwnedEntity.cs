using Snowfake.ix;

namespace Cephalon.Extensions.Entities;

public interface ITenantOwnedEntity
{
    Sfid tenant_id { get; set; }
}
