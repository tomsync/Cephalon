namespace Cephalon.Core.Multitenancy;

public sealed record TenantModuleSubscriptionSelection(
    string module_key,
    bool enabled = true,
    string? plan_code = null,
    DateTimeOffset? effective_from = null,
    DateTimeOffset? effective_until = null,
    string? configuration_json = null);
