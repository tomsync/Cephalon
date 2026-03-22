namespace Cephalon.Core.Multitenancy;

public sealed record TenantProvisioningRequest(
    string name,
    string slug,
    string? owner_user_id,
    string? tier,
    TenantDeploymentMode deployment_mode,
    IReadOnlyList<string> subdomains,
    IReadOnlyList<string> custom_domains,
    IReadOnlyList<TenantDatabaseRoute> database_routes,
    IReadOnlyList<TenantModuleSubscriptionSelection>? module_subscriptions = null);
