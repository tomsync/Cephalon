namespace Neza.Contracts.Identity;

public sealed record BootstrapAdminRequest(
    string email,
    string? user_name,
    string display_name,
    string password,
    string? phone_number,
    string? bio);

public sealed record RegisterIdentityUserRequest(
    string email,
    string? user_name,
    string display_name,
    string password,
    string? phone_number,
    string? bio);

public sealed record LoginIdentityRequest(
    string user_name_or_email,
    string password,
    string? two_factor_code,
    string? recovery_code);

public sealed record RefreshIdentityTokenRequest(string refresh_token);

public sealed record LogoutIdentityRequest(string? refresh_token);

public sealed record ConfirmEmailRequest(
    long user_id,
    string token);

public sealed record ForgotPasswordRequest(string email);

public sealed record ResetPasswordRequest(
    string email,
    string token,
    string new_password);

public sealed record ChangePasswordRequest(
    string current_password,
    string new_password);

public sealed record SetPasswordRequest(string new_password);

public sealed record GeneratePhoneNumberChangeTokenRequest(string new_phone_number);

public sealed record ConfirmPhoneNumberChangeRequest(
    string new_phone_number,
    string token);

public sealed record EnableTwoFactorRequest(string verification_code);

public sealed record IdentityRoleRequest(string role_name);

public sealed record IdentityClaimRequest(
    string claim_type,
    string? claim_value);

public sealed record IdentityRoleClaimRequest(
    string role_name,
    string claim_type,
    string? claim_value);

public sealed record RemoveCurrentLoginRequest(
    string login_provider,
    string provider_key);
