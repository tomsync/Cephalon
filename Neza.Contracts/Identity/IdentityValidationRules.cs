using FluentValidation;
using System.Linq.Expressions;

namespace Neza.Contracts.Identity;

public static class IdentityValidationRules
{
    public static void AddIdentityUserRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> emailSelector,
        Expression<Func<T, string?>> userNameSelector,
        Expression<Func<T, string>> displayNameSelector,
        Expression<Func<T, string>> passwordSelector,
        Expression<Func<T, string?>> phoneNumberSelector,
        Expression<Func<T, string?>> bioSelector)
    {
        validator.RuleFor(emailSelector)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);

        validator.RuleFor(userNameSelector).MaximumLength(256);
        validator.RuleFor(displayNameSelector).NotEmpty().MaximumLength(200);
        validator.RuleFor(passwordSelector).NotEmpty();
        validator.RuleFor(phoneNumberSelector).MaximumLength(32);
        validator.RuleFor(bioSelector).MaximumLength(2000);
    }

    public static void AddLoginRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> userNameOrEmailSelector,
        Expression<Func<T, string>> passwordSelector)
    {
        validator.RuleFor(userNameOrEmailSelector)
            .NotEmpty()
            .MaximumLength(320);

        validator.RuleFor(passwordSelector).NotEmpty();
    }

    public static void AddRefreshTokenRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> refreshTokenSelector)
    {
        validator.RuleFor(refreshTokenSelector)
            .NotEmpty()
            .MaximumLength(2048);
    }

    public static void AddIdentifierAndTokenRules<T, TId>(
        this AbstractValidator<T> validator,
        Expression<Func<T, TId>> idSelector,
        Expression<Func<T, string>> tokenSelector)
    {
        validator.RuleFor(idSelector).NotEmpty();
        validator.RuleFor(tokenSelector).NotEmpty();
    }

    public static void AddEmailRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> emailSelector)
    {
        validator.RuleFor(emailSelector)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);
    }

    public static void AddResetPasswordRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> emailSelector,
        Expression<Func<T, string>> tokenSelector,
        Expression<Func<T, string>> newPasswordSelector)
    {
        validator.AddEmailRules(emailSelector);
        validator.RuleFor(tokenSelector).NotEmpty();
        validator.RuleFor(newPasswordSelector).NotEmpty();
    }

    public static void AddChangePasswordRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> currentPasswordSelector,
        Expression<Func<T, string>> newPasswordSelector)
    {
        validator.RuleFor(currentPasswordSelector).NotEmpty();
        validator.RuleFor(newPasswordSelector).NotEmpty();
    }

    public static void AddSinglePasswordRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> passwordSelector)
    {
        validator.RuleFor(passwordSelector).NotEmpty();
    }

    public static void AddPhoneNumberRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> phoneNumberSelector)
    {
        validator.RuleFor(phoneNumberSelector)
            .NotEmpty()
            .MaximumLength(32);
    }

    public static void AddPhoneNumberConfirmationRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> phoneNumberSelector,
        Expression<Func<T, string>> tokenSelector)
    {
        validator.AddPhoneNumberRules(phoneNumberSelector);
        validator.RuleFor(tokenSelector).NotEmpty();
    }

    public static void AddVerificationCodeRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> verificationCodeSelector)
    {
        validator.RuleFor(verificationCodeSelector).NotEmpty();
    }

    public static void AddRoleNameRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> roleNameSelector)
    {
        validator.RuleFor(roleNameSelector)
            .NotEmpty()
            .MaximumLength(256);
    }

    public static void AddClaimRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> claimTypeSelector,
        Expression<Func<T, string?>> claimValueSelector)
    {
        validator.RuleFor(claimTypeSelector)
            .NotEmpty()
            .MaximumLength(256);

        validator.RuleFor(claimValueSelector).MaximumLength(2048);
    }

    public static void AddRoleClaimRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> roleNameSelector,
        Expression<Func<T, string>> claimTypeSelector,
        Expression<Func<T, string?>> claimValueSelector)
    {
        validator.AddRoleNameRules(roleNameSelector);
        validator.AddClaimRules(claimTypeSelector, claimValueSelector);
    }

    public static void AddExternalLoginRules<T>(
        this AbstractValidator<T> validator,
        Expression<Func<T, string>> loginProviderSelector,
        Expression<Func<T, string>> providerKeySelector)
    {
        validator.RuleFor(loginProviderSelector)
            .NotEmpty()
            .MaximumLength(128);

        validator.RuleFor(providerKeySelector)
            .NotEmpty()
            .MaximumLength(256);
    }
}
