using Cephalon.Core.Models.Settings;

namespace Cephalon.Core.Multitenancy;

public sealed record TenantDatabaseRoute(
    string database_role,
    DatabaseProviderKind provider,
    string? connection_string_name,
    string? connection_string,
    string? database_name,
    bool enabled = true);
