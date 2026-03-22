using Cephalon.Core.Contracts;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;

namespace Neza.Features.Tenants;

public sealed record TenantDomainResponse(
    long id,
    string host,
    TenantDomainKind kind,
    bool is_primary,
    bool is_verified,
    bool is_system_owned);

public sealed record TenantDatabaseRouteResponse(
    string database_role,
    DatabaseProviderKind provider,
    string? connection_string_name,
    string? database_name,
    bool enabled);

public sealed record TenantModuleSubscriptionResponse(
    string module_key,
    string display_name,
    bool enabled,
    bool enabled_by_default,
    bool is_foundation,
    IReadOnlyList<string> dependencies,
    string? plan_code,
    DateTimeOffset? effective_from,
    DateTimeOffset? effective_until,
    string? configuration_json);

public sealed record TenantMembershipResponse(
    long membership_id,
    long tenant_id,
    long platform_user_id,
    string primary_email,
    string? user_name,
    string display_name,
    string? phone_number,
    string? tenant_user_id,
    TenantMembershipStatus status,
    bool is_owner,
    bool is_default_tenant,
    IReadOnlyList<string> role_names);

public sealed record TenantResponse(
    long tenant_id,
    string? slug,
    string? display_name,
    string? owner_user_id,
    string? matched_host,
    TenantDeploymentMode deployment_mode,
    bool uses_dedicated_database,
    IReadOnlyList<TenantDomainResponse> domains,
    IReadOnlyList<TenantDatabaseRouteResponse> database_routes,
    IReadOnlyList<TenantModuleSubscriptionResponse> module_subscriptions);
