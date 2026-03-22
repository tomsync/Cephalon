using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Cephalon.Core.Contracts;

public sealed class PlatformUserEntity : AuditableEntity
{
    public Sfid id { get; set; }
    public string primary_email { get; set; } = default!;
    public string normalized_primary_email { get; set; } = default!;
    public string? user_name { get; set; }
    public string? normalized_user_name { get; set; }
    public string display_name { get; set; } = default!;
    public string? phone_number { get; set; }
    public Sfid? default_tenant_id { get; set; }
    public bool enabled { get; set; } = true;
    public DateTimeOffset? last_signed_in_at { get; set; }
}
