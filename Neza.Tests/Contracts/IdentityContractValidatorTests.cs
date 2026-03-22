using FluentAssertions;
using Neza.Contracts.Identity;
using Neza.Features.Identity;

namespace Neza.Tests.Contracts;

public class IdentityContractValidatorTests
{
    [Fact]
    public void RegisterRequestValidator_ShouldRejectMissingRequiredFields()
    {
        var validator = new RegisterIdentityUserRequestValidator();

        var result = validator.Validate(new RegisterIdentityUserRequest(
            email: string.Empty,
            user_name: null,
            display_name: string.Empty,
            password: string.Empty,
            phone_number: null,
            bio: null));

        result.IsValid.Should().BeFalse();
        result.Errors.Select(error => error.PropertyName)
            .Should()
            .Contain(new[] { "email", "display_name", "password" });
    }

    [Fact]
    public void RegisterCommandValidator_ShouldMatchContractValidatorRules()
    {
        var request = new RegisterIdentityUserRequest(
            email: "not-an-email",
            user_name: new string('u', 257),
            display_name: string.Empty,
            password: string.Empty,
            phone_number: new string('1', 33),
            bio: new string('b', 2001));

        var requestResult = new RegisterIdentityUserRequestValidator().Validate(request);
        var commandResult = new RegisterIdentityUserCommandValidator().Validate(new RegisterIdentityUserCommand(
            request.email,
            request.user_name,
            request.display_name,
            request.password,
            request.phone_number,
            request.bio));

        requestResult.IsValid.Should().BeFalse();
        commandResult.IsValid.Should().BeFalse();
        commandResult.Errors.Select(error => error.PropertyName)
            .Should()
            .BeEquivalentTo(requestResult.Errors.Select(error => error.PropertyName));
    }

    [Fact]
    public void LoginRequestValidator_ShouldAcceptValidPayload()
    {
        var validator = new LoginIdentityRequestValidator();

        var result = validator.Validate(new LoginIdentityRequest(
            user_name_or_email: "admin@example.com",
            password: "pass-123",
            two_factor_code: null,
            recovery_code: null));

        result.IsValid.Should().BeTrue();
    }
}
