namespace Cephalon.Core.Authorization;

public sealed record PermissionModuleDefinition(
    string module_key,
    string display_name,
    IReadOnlyList<PermissionDefinition> permissions);
