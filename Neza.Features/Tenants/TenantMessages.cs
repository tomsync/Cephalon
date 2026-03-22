using Cephalon.Core.Contracts;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Snowfake.ix;

namespace Neza.Features.Tenants;

public sealed record GetCurrentTenantQuery();

public sealed record ProvisionTenantCommand(
    string name,
    string slug,
    string? owner_user_id,
    string? tier,
    TenantDeploymentMode deployment_mode,
    IReadOnlyList<string> subdomains,
    IReadOnlyList<string> custom_domains,
    IReadOnlyList<TenantDatabaseRouteCommand> database_routes,
    IReadOnlyList<TenantModuleSubscriptionCommand>? module_subscriptions = null);

public sealed record AddCurrentTenantSystemSubdomainsCommand(IReadOnlyList<string> subdomains);

public sealed record AddCurrentTenantCustomDomainsCommand(IReadOnlyList<string> hosts);

public sealed record MoveCurrentTenantToDedicatedCommand(IReadOnlyList<TenantDatabaseRouteCommand> database_routes);

public sealed record MoveCurrentTenantToSharedCommand();

public sealed record GetCurrentTenantModuleSubscriptionsQuery();

public sealed record GetCurrentTenantMembershipsQuery();

public sealed record SetCurrentTenantMembershipCommand(
    Sfid? platform_user_id,
    string email,
    string? user_name,
    string display_name,
    string? phone_number,
    string? tenant_user_id,
    bool is_owner = false,
    TenantMembershipStatus status = TenantMembershipStatus.Active,
    IReadOnlyList<string>? role_names = null);

public sealed record SetCurrentTenantModuleSubscriptionsCommand(IReadOnlyList<TenantModuleSubscriptionCommand> module_subscriptions);

public sealed record TenantDatabaseRouteCommand(
    string database_role,
    DatabaseProviderKind provider,
    string? connection_string_name,
    string? connection_string,
    string? database_name,
    bool enabled = true);

public sealed record TenantModuleSubscriptionCommand(
    string module_key,
    bool enabled = true,
    string? plan_code = null,
    DateTimeOffset? effective_from = null,
    DateTimeOffset? effective_until = null,
    string? configuration_json = null);
