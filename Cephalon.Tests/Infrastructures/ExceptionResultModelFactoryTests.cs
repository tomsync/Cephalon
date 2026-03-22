using Cephalon.Core.Utilities;
using FluentAssertions;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace Cephalon.Tests.Infrastructures;

public class ExceptionResultModelFactoryTests
{
    [Fact]
    public void Create_ShouldMapValidationExceptionToBadRequestResult()
    {
        var exception = new ValidationException(
        [
            new FluentValidation.Results.ValidationFailure("email", "Email is required")
        ]);

        var result = ExceptionResultModelFactory.Create(exception);

        result.status_code.Should().Be(StatusCodes.Status400BadRequest);
        result.errors.Should().ContainSingle(error => error.key == "email" && error.message == "Email is required");
    }

    [Fact]
    public void ResolveStatusCode_ShouldMapKeyNotFoundToNotFound()
    {
        var statusCode = ExceptionResultModelFactory.ResolveStatusCode(new KeyNotFoundException("missing"));

        statusCode.Should().Be(StatusCodes.Status404NotFound);
    }
}
