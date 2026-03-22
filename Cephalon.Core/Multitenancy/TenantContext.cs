using Snowfake.ix;

namespace Cephalon.Core.Multitenancy;

public sealed record TenantContext(
    bool enabled,
    bool resolved,
    Sfid? tenant_id,
    string? slug,
    string? normalized_slug,
    string? display_name,
    string? owner_user_id,
    string? matched_host,
    bool is_system_owned_domain,
    TenantDeploymentMode deployment_mode,
    IReadOnlyDictionary<string, TenantDatabaseRoute> database_routes)
{
    public static TenantContext Disabled { get; } = new(
        enabled: false,
        resolved: false,
        tenant_id: null,
        slug: null,
        normalized_slug: null,
        display_name: null,
        owner_user_id: null,
        matched_host: null,
        is_system_owned_domain: false,
        deployment_mode: TenantDeploymentMode.SharedDatabase,
        database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase));

    public static TenantContext Unresolved(bool enabled)
        => new(
            enabled,
            resolved: false,
            tenant_id: null,
            slug: null,
            normalized_slug: null,
            display_name: null,
            owner_user_id: null,
            matched_host: null,
            is_system_owned_domain: false,
            TenantDeploymentMode.SharedDatabase,
            new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase));

    public bool uses_dedicated_database
        => deployment_mode == TenantDeploymentMode.DedicatedDatabase
            && database_routes.Count > 0;
}
