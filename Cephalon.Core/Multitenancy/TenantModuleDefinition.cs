namespace Cephalon.Core.Multitenancy;

public sealed record TenantModuleDefinition(
    string module_key,
    string display_name,
    bool enabled_by_default,
    bool is_foundation,
    IReadOnlyList<string> dependencies);
