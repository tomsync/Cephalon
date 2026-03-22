using FluentValidation;

namespace Neza.Contracts.Identity;

public sealed class BootstrapAdminRequestValidator : AbstractValidator<BootstrapAdminRequest>
{
    public BootstrapAdminRequestValidator()
        => this.AddIdentityUserRules(
            x => x.email,
            x => x.user_name,
            x => x.display_name,
            x => x.password,
            x => x.phone_number,
            x => x.bio);
}

public sealed class RegisterIdentityUserRequestValidator : AbstractValidator<RegisterIdentityUserRequest>
{
    public RegisterIdentityUserRequestValidator()
        => this.AddIdentityUserRules(
            x => x.email,
            x => x.user_name,
            x => x.display_name,
            x => x.password,
            x => x.phone_number,
            x => x.bio);
}

public sealed class LoginIdentityRequestValidator : AbstractValidator<LoginIdentityRequest>
{
    public LoginIdentityRequestValidator()
        => this.AddLoginRules(x => x.user_name_or_email, x => x.password);
}

public sealed class RefreshIdentityTokenRequestValidator : AbstractValidator<RefreshIdentityTokenRequest>
{
    public RefreshIdentityTokenRequestValidator()
        => this.AddRefreshTokenRules(x => x.refresh_token);
}

public sealed class LogoutIdentityRequestValidator : AbstractValidator<LogoutIdentityRequest>
{
    public LogoutIdentityRequestValidator()
        => RuleFor(x => x.refresh_token).MaximumLength(2048);
}

public sealed class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
        => this.AddIdentifierAndTokenRules(x => x.user_id, x => x.token);
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
        => this.AddEmailRules(x => x.email);
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
        => this.AddResetPasswordRules(x => x.email, x => x.token, x => x.new_password);
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
        => this.AddChangePasswordRules(x => x.current_password, x => x.new_password);
}

public sealed class SetPasswordRequestValidator : AbstractValidator<SetPasswordRequest>
{
    public SetPasswordRequestValidator()
        => this.AddSinglePasswordRules(x => x.new_password);
}

public sealed class GeneratePhoneNumberChangeTokenRequestValidator : AbstractValidator<GeneratePhoneNumberChangeTokenRequest>
{
    public GeneratePhoneNumberChangeTokenRequestValidator()
        => this.AddPhoneNumberRules(x => x.new_phone_number);
}

public sealed class ConfirmPhoneNumberChangeRequestValidator : AbstractValidator<ConfirmPhoneNumberChangeRequest>
{
    public ConfirmPhoneNumberChangeRequestValidator()
        => this.AddPhoneNumberConfirmationRules(x => x.new_phone_number, x => x.token);
}

public sealed class EnableTwoFactorRequestValidator : AbstractValidator<EnableTwoFactorRequest>
{
    public EnableTwoFactorRequestValidator()
        => this.AddVerificationCodeRules(x => x.verification_code);
}

public sealed class IdentityRoleRequestValidator : AbstractValidator<IdentityRoleRequest>
{
    public IdentityRoleRequestValidator()
        => this.AddRoleNameRules(x => x.role_name);
}

public sealed class IdentityClaimRequestValidator : AbstractValidator<IdentityClaimRequest>
{
    public IdentityClaimRequestValidator()
        => this.AddClaimRules(x => x.claim_type, x => x.claim_value);
}

public sealed class IdentityRoleClaimRequestValidator : AbstractValidator<IdentityRoleClaimRequest>
{
    public IdentityRoleClaimRequestValidator()
        => this.AddRoleClaimRules(x => x.role_name, x => x.claim_type, x => x.claim_value);
}

public sealed class RemoveCurrentLoginRequestValidator : AbstractValidator<RemoveCurrentLoginRequest>
{
    public RemoveCurrentLoginRequestValidator()
        => this.AddExternalLoginRules(x => x.login_provider, x => x.provider_key);
}
