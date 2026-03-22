namespace Cephalon.Core.Authorization;

public sealed record PermissionDefinition(
    string permission_key,
    string display_name,
    string description);
