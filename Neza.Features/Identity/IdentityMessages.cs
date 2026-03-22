using Cephalon.Extensions.Behaviors;
using Snowfake.ix;

namespace Neza.Features.Identity;

[Transactional]
public sealed record BootstrapAdminCommand(
    string email,
    string? user_name,
    string display_name,
    string password,
    string? phone_number,
    string? bio);

[Transactional]
public sealed record RegisterIdentityUserCommand(
    string email,
    string? user_name,
    string display_name,
    string password,
    string? phone_number,
    string? bio);

public sealed record LoginIdentityCommand(
    string user_name_or_email,
    string password,
    string? two_factor_code,
    string? recovery_code);

public sealed record GetCurrentIdentityUserQuery();

public sealed record ListCurrentIdentityMembershipsQuery();

public sealed record RefreshIdentityAccessTokenCommand(string refresh_token);

public sealed record LogoutIdentitySessionCommand(string? refresh_token);

public sealed record GenerateEmailConfirmationTokenCommand();

[Transactional]
public sealed record ConfirmIdentityEmailCommand(
    Sfid user_id,
    string token);

public sealed record ForgotIdentityPasswordCommand(string email);

[Transactional]
public sealed record ResetIdentityPasswordCommand(
    string email,
    string token,
    string new_password);

[Transactional]
public sealed record ChangeIdentityPasswordCommand(
    string current_password,
    string new_password);

[Transactional]
public sealed record SetIdentityPasswordCommand(string new_password);

public sealed record GeneratePhoneNumberChangeTokenCommand(string new_phone_number);

[Transactional]
public sealed record ConfirmPhoneNumberChangeCommand(
    string new_phone_number,
    string token);

[Transactional]
public sealed record BeginAuthenticatorSetupCommand();

[Transactional]
public sealed record EnableTwoFactorCommand(string verification_code);

[Transactional]
public sealed record DisableTwoFactorCommand();

[Transactional]
public sealed record RegenerateRecoveryCodesCommand();

public sealed record ListCurrentIdentityLoginsQuery();

[Transactional]
public sealed record RemoveCurrentIdentityLoginCommand(
    string login_provider,
    string provider_key);

public sealed record GetIdentityUserByIdQuery(Sfid user_id);

public sealed record ListIdentityRolesQuery();

public sealed record ListPermissionCatalogQuery();

[Transactional]
public sealed record CreateIdentityRoleCommand(string role_name);

[Transactional]
public sealed record AssignIdentityUserRoleCommand(
    Sfid user_id,
    string role_name);

[Transactional]
public sealed record RemoveIdentityUserRoleCommand(
    Sfid user_id,
    string role_name);

[Transactional]
public sealed record AddIdentityUserClaimCommand(
    Sfid user_id,
    string claim_type,
    string? claim_value);

[Transactional]
public sealed record RemoveIdentityUserClaimCommand(
    Sfid user_id,
    string claim_type,
    string? claim_value);

[Transactional]
public sealed record AddIdentityRoleClaimCommand(
    string role_name,
    string claim_type,
    string? claim_value);

[Transactional]
public sealed record RemoveIdentityRoleClaimCommand(
    string role_name,
    string claim_type,
    string? claim_value);
