using Cephalon.Core.Contracts;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;

namespace Neza.Features.Tenants;

public sealed record TenantDatabaseRouteRequest(
    string database_role,
    DatabaseProviderKind provider,
    string? connection_string_name,
    string? connection_string,
    string? database_name,
    bool enabled = true);

public sealed record TenantModuleSubscriptionRequest(
    string module_key,
    bool enabled = true,
    string? plan_code = null,
    DateTimeOffset? effective_from = null,
    DateTimeOffset? effective_until = null,
    string? configuration_json = null);

public sealed record ProvisionTenantRequest(
    string name,
    string slug,
    string? owner_user_id,
    string? tier,
    TenantDeploymentMode deployment_mode,
    IReadOnlyList<string> subdomains,
    IReadOnlyList<string> custom_domains,
    IReadOnlyList<TenantDatabaseRouteRequest> database_routes,
    IReadOnlyList<TenantModuleSubscriptionRequest>? module_subscriptions = null);

public sealed record AddTenantSystemSubdomainsRequest(IReadOnlyList<string> subdomains);

public sealed record AddTenantCustomDomainsRequest(IReadOnlyList<string> hosts);

public sealed record MoveTenantToDedicatedRequest(IReadOnlyList<TenantDatabaseRouteRequest> database_routes);

public sealed record TenantMembershipUpsertRequest(
    long? platform_user_id,
    string email,
    string? user_name,
    string display_name,
    string? phone_number,
    string? tenant_user_id,
    bool is_owner = false,
    TenantMembershipStatus status = TenantMembershipStatus.Active,
    IReadOnlyList<string>? role_names = null);

public sealed record SetTenantModuleSubscriptionsRequest(IReadOnlyList<TenantModuleSubscriptionRequest> module_subscriptions);
