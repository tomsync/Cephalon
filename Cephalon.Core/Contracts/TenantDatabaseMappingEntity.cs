using Cephalon.Core.Models.Settings;
using Cephalon.Extensions.Entities;
using Snowfake.ix;

namespace Cephalon.Core.Contracts;

public sealed class TenantDatabaseMappingEntity : AuditableEntity
{
    public Sfid id { get; set; }
    public Sfid tenant_id { get; set; }
    public string database_role { get; set; } = default!;
    public DatabaseProviderKind provider { get; set; } = DatabaseProviderKind.PostgreSql;
    public string? connection_string_name { get; set; }
    public string? connection_string { get; set; }
    public string? database_name { get; set; }
    public bool enabled { get; set; } = true;
}
