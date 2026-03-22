namespace Neza.Contracts.Identity;

public sealed record IdentityClaimResponse(
    string claim_type,
    string? claim_value);

public sealed record IdentityExternalLoginResponse(
    string login_provider,
    string provider_key,
    string? provider_display_name);

public sealed record IdentityUserResponse(
    long id,
    long? platform_user_id,
    string user_name,
    string email,
    bool email_confirmed,
    string? phone_number,
    bool phone_number_confirmed,
    bool two_factor_enabled,
    bool lockout_enabled,
    DateTimeOffset? lockout_end,
    int access_failed_count,
    string display_name,
    string? bio,
    IReadOnlyList<string> roles,
    IReadOnlyList<IdentityClaimResponse> claims,
    DateTimeOffset created_at);

public sealed record IdentityMembershipResponse(
    long membership_id,
    long tenant_id,
    string? tenant_slug,
    string? tenant_display_name,
    long platform_user_id,
    string primary_email,
    string? user_name,
    string display_name,
    string? phone_number,
    string? tenant_user_id,
    string status,
    bool is_owner,
    bool is_default_tenant,
    IReadOnlyList<string> role_names);

public sealed record IdentityRoleResponse(
    long id,
    string name,
    IReadOnlyList<IdentityClaimResponse> claims);

public sealed record IdentityPermissionResponse(
    string permission_key,
    string display_name,
    string description);

public sealed record IdentityPermissionModuleResponse(
    string module_key,
    string display_name,
    IReadOnlyList<IdentityPermissionResponse> permissions);

public sealed record IdentitySessionResponse(
    IdentityUserResponse? user,
    string? access_token,
    string? token_type,
    DateTimeOffset? expires_at,
    string? refresh_token,
    DateTimeOffset? refresh_expires_at,
    bool requires_two_factor);

public sealed record IdentityTokenValueResponse(
    string purpose,
    long? user_id,
    string? token);

public sealed record IdentityStatusResponse(string message);

public sealed record IdentityAuthenticatorSetupResponse(
    string shared_key,
    string authenticator_uri);

public sealed record IdentityRecoveryCodesResponse(IReadOnlyList<string> recovery_codes);
