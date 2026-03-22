using Cephalon.Extensions;
using Cephalon.Extensions.Models;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace Cephalon.Core.Utilities;

public static class ExceptionResultModelFactory
{
    public static ResultModel<object> Create(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            ValidationException validationException => ResultModel.FromValidation<object>(
                validationException,
                title: null,
                message: null,
                statusCode: StatusCodes.Status400BadRequest),
            _ => ResultModel.FromException<object>(
                exception,
                ResolveStatusCode(exception),
                includeFull: AppEnvironment.isLocal || AppEnvironment.isDevelopment)
        };
    }

    public static int ResolveStatusCode(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            OperationCanceledException => 499,
            ArgumentException => StatusCodes.Status400BadRequest,
            ValidationException => StatusCodes.Status400BadRequest,
            UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
            KeyNotFoundException => StatusCodes.Status404NotFound,
            TimeoutException => StatusCodes.Status504GatewayTimeout,
            HttpRequestException => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status500InternalServerError
        };
    }
}
