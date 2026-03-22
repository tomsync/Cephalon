using FluentValidation;

namespace Neza.Features.Identity;

public sealed class BootstrapAdminCommandValidator : AbstractValidator<BootstrapAdminCommand>
{
    public BootstrapAdminCommandValidator()
        => this.AddIdentityUserRules(
            x => x.email,
            x => x.user_name,
            x => x.display_name,
            x => x.password,
            x => x.phone_number,
            x => x.bio);
}

public sealed class RegisterIdentityUserCommandValidator : AbstractValidator<RegisterIdentityUserCommand>
{
    public RegisterIdentityUserCommandValidator()
        => this.AddIdentityUserRules(
            x => x.email,
            x => x.user_name,
            x => x.display_name,
            x => x.password,
            x => x.phone_number,
            x => x.bio);
}

public sealed class LoginIdentityCommandValidator : AbstractValidator<LoginIdentityCommand>
{
    public LoginIdentityCommandValidator()
        => this.AddLoginRules(x => x.user_name_or_email, x => x.password);
}

public sealed class RefreshIdentityAccessTokenCommandValidator : AbstractValidator<RefreshIdentityAccessTokenCommand>
{
    public RefreshIdentityAccessTokenCommandValidator()
        => this.AddRefreshTokenRules(x => x.refresh_token);
}

public sealed class ConfirmIdentityEmailCommandValidator : AbstractValidator<ConfirmIdentityEmailCommand>
{
    public ConfirmIdentityEmailCommandValidator()
        => this.AddIdentifierAndTokenRules(x => x.user_id, x => x.token);
}

public sealed class ForgotIdentityPasswordCommandValidator : AbstractValidator<ForgotIdentityPasswordCommand>
{
    public ForgotIdentityPasswordCommandValidator()
        => this.AddEmailRules(x => x.email);
}

public sealed class ResetIdentityPasswordCommandValidator : AbstractValidator<ResetIdentityPasswordCommand>
{
    public ResetIdentityPasswordCommandValidator()
        => this.AddResetPasswordRules(x => x.email, x => x.token, x => x.new_password);
}

public sealed class ChangeIdentityPasswordCommandValidator : AbstractValidator<ChangeIdentityPasswordCommand>
{
    public ChangeIdentityPasswordCommandValidator()
        => this.AddChangePasswordRules(x => x.current_password, x => x.new_password);
}

public sealed class SetIdentityPasswordCommandValidator : AbstractValidator<SetIdentityPasswordCommand>
{
    public SetIdentityPasswordCommandValidator()
        => this.AddSinglePasswordRules(x => x.new_password);
}

public sealed class GeneratePhoneNumberChangeTokenCommandValidator : AbstractValidator<GeneratePhoneNumberChangeTokenCommand>
{
    public GeneratePhoneNumberChangeTokenCommandValidator()
        => this.AddPhoneNumberRules(x => x.new_phone_number);
}

public sealed class ConfirmPhoneNumberChangeCommandValidator : AbstractValidator<ConfirmPhoneNumberChangeCommand>
{
    public ConfirmPhoneNumberChangeCommandValidator()
        => this.AddPhoneNumberConfirmationRules(x => x.new_phone_number, x => x.token);
}

public sealed class EnableTwoFactorCommandValidator : AbstractValidator<EnableTwoFactorCommand>
{
    public EnableTwoFactorCommandValidator()
        => this.AddVerificationCodeRules(x => x.verification_code);
}

public sealed class RemoveCurrentIdentityLoginCommandValidator : AbstractValidator<RemoveCurrentIdentityLoginCommand>
{
    public RemoveCurrentIdentityLoginCommandValidator()
        => this.AddExternalLoginRules(x => x.login_provider, x => x.provider_key);
}

public sealed class CreateIdentityRoleCommandValidator : AbstractValidator<CreateIdentityRoleCommand>
{
    public CreateIdentityRoleCommandValidator()
        => this.AddRoleNameRules(x => x.role_name);
}

public sealed class AssignIdentityUserRoleCommandValidator : AbstractValidator<AssignIdentityUserRoleCommand>
{
    public AssignIdentityUserRoleCommandValidator()
    {
        RuleFor(x => x.user_id).NotEmpty();
        this.AddRoleNameRules(x => x.role_name);
    }
}

public sealed class RemoveIdentityUserRoleCommandValidator : AbstractValidator<RemoveIdentityUserRoleCommand>
{
    public RemoveIdentityUserRoleCommandValidator()
    {
        RuleFor(x => x.user_id).NotEmpty();
        this.AddRoleNameRules(x => x.role_name);
    }
}

public sealed class AddIdentityUserClaimCommandValidator : AbstractValidator<AddIdentityUserClaimCommand>
{
    public AddIdentityUserClaimCommandValidator()
    {
        RuleFor(x => x.user_id).NotEmpty();
        this.AddClaimRules(x => x.claim_type, x => x.claim_value);
    }
}

public sealed class RemoveIdentityUserClaimCommandValidator : AbstractValidator<RemoveIdentityUserClaimCommand>
{
    public RemoveIdentityUserClaimCommandValidator()
    {
        RuleFor(x => x.user_id).NotEmpty();
        this.AddClaimRules(x => x.claim_type, x => x.claim_value);
    }
}

public sealed class AddIdentityRoleClaimCommandValidator : AbstractValidator<AddIdentityRoleClaimCommand>
{
    public AddIdentityRoleClaimCommandValidator()
        => this.AddRoleClaimRules(x => x.role_name, x => x.claim_type, x => x.claim_value);
}

public sealed class RemoveIdentityRoleClaimCommandValidator : AbstractValidator<RemoveIdentityRoleClaimCommand>
{
    public RemoveIdentityRoleClaimCommandValidator()
        => this.AddRoleClaimRules(x => x.role_name, x => x.claim_type, x => x.claim_value);
}
