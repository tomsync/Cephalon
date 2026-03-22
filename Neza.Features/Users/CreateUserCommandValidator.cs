using FluentValidation;
using Neza.Infrastructure.Users;

namespace Neza.Features.Users;

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator(IUserEmailUniquenessChecker emailChecker)
    {
        RuleFor(x => x.email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320)
            .MustAsync(async (email, ct) => !await emailChecker.ExistsByEmailAsync(email, ct))
            .WithMessage("Email already exists.");

        RuleFor(x => x.display_name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.bio)
            .MaximumLength(2000);
    }
}
