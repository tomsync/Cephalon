using Cephalon.Extensions;
using Cephalon.Extensions.Models;
using Cephalon.Extensions.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace Cephalon.Core.Factory;

internal static class InvalidModelStateResponseFactory
{
    public static IActionResult Create(ActionContext context)
    {
        var localize = context.HttpContext.RequestServices.GetService<ILocalizationService>();

        int httpStatusCode = context.HttpContext.Response.StatusCode;
        if (httpStatusCode < 400 || httpStatusCode >= 500)
        {
            httpStatusCode = StatusCodes.Status400BadRequest;
            context.HttpContext.Response.StatusCode = httpStatusCode;
        }

        var errors = context.ModelState
            .Where(kvp => kvp.Value.Errors.Count > 0)
            .SelectMany(kvp => kvp.Value.Errors.Select(e => ToError(localize, kvp.Key, e)))
            .ToList();

        var body = new ResultModel<object>
        {
            errors = errors,
            status_code = httpStatusCode
        };

        return new BadRequestObjectResult(body);
    }

    private static Error ToError(ILocalizationService? localize, string key, ModelError modelError)
    {
        if (AppEnvironment.GetSystemEnvironment<bool>("ErrorDetails"))
        {
            return new Error
            {
                key = key,
                message = modelError.ErrorMessage
            };
        }

        var (resourceKey, fallbackMessage) = ClassifyModelError(modelError);

        var message = localize == null
            ? fallbackMessage
            : localize.GetDefaultString(resourceKey, fallbackMessage);

        return new Error
        {
            key = key,
            message = message
        };
    }

    private static (string resourceKey, string fallbackMessage) ClassifyModelError(ModelError modelError)
    {
        var ex = modelError.Exception;

        if (ex is JsonException)
        {
            return ("Validation.InvalidJsonOrType", "Invalid JSON or incorrect data type.");
        }

        if (ex is FormatException)
        {
            return ("Validation.InvalidFormat", "Invalid format.");
        }

        if (ex is OverflowException)
        {
            return ("Validation.OutOfRange", "Value is out of range.");
        }

        if (ex is InvalidCastException)
        {
            return ("Validation.TypeMismatch", "Incorrect data type.");
        }

        if (ex is ArgumentException)
        {
            return ("Validation.InvalidValue", "Invalid value.");
        }

        var msg = modelError.ErrorMessage ?? string.Empty;

        if (Contains(msg, "A non-empty request body is required"))
        {
            return ("Validation.BodyRequired", "Request body is required.");
        }

        if (Contains(msg, "The JSON value could not be converted"))
        {
            return ("Validation.TypeMismatch", "Incorrect data type.");
        }

        if (Contains(msg, "is required"))
        {
            return ("Validation.Required", "This field is required.");
        }

        if (Contains(msg, "The value '' is invalid") ||
            (Contains(msg, "The value '") && Contains(msg, "' is not valid")))
        {
            return ("Validation.InvalidValue", "Invalid value.");
        }

        return ("Validation.InvalidRequest", "Invalid request.");
    }

    private static bool Contains(string source, string value) =>
        source.Contains(value, StringComparison.OrdinalIgnoreCase);
}
