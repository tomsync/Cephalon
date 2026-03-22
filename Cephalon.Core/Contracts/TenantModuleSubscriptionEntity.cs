using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Cephalon.Core.Contracts;

public sealed class TenantModuleSubscriptionEntity : AuditableEntity
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
    public string module_key { get; set; } = default!;
    public bool enabled { get; set; } = true;
    public string? plan_code { get; set; }
    public DateTimeOffset? effective_from { get; set; }
    public DateTimeOffset? effective_until { get; set; }
    public string? configuration_json { get; set; }
}
