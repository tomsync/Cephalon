using Cephalon.Extensions.Models;
using FluentValidation;
using Microsoft.AspNetCore.Http;


namespace Cephalon.Extensions.Models;

public static class ResultModel
{
    /// <summary>
    /// Create a successful ResultModel with HTTP 200 by default.
    /// </summary>
    public static ResultModel<TData> Ok<TData>(TData data, string? message = null, string? title = null)
    {
        return FromStatus<TData>(data, StatusCodes.Status200OK, message, title);
    }

    public static ResultModel<TData> Created<TData>(TData data, string? message = null, string? title = null)
    {
        return FromStatus<TData>(data, StatusCodes.Status201Created, message, title);
    }

    public static ResultModel<TData> FromStatus<TData>(TData data, int statusCode, string? message = null, string? title = null)
    {
        return new ResultModel<TData>(data, statusCode, title, message);
    }


    public static ResultModel<TData> Fail<TData>(string message, int statusCode = StatusCodes.Status400BadRequest, IEnumerable<Error>? errors = null, string? title = null)
    {
        return new ResultModel<TData>
        {
            data = default!,
            status_code = statusCode,
            message = message,
            title = title,
            errors = errors?.ToList() ?? new List<Error>()
        };
    }

    public static ResultModel<TData> FromValidation<TData>(ValidationException ex, int statusCode = StatusCodes.Status400BadRequest)
    {
        var list = ex.Errors?
            .Select(e => new Error { key = e.PropertyName, message = e.ErrorMessage, severity = default })
            .ToList() ?? new List<Error>();

        return new ResultModel<TData>
        {
            status_code = statusCode,
            message = "Validation failed",
            errors = list
        };
    }

    public static ResultModel<TData> FromValidation<TData>(ValidationException ex, string? title = null, string? message = null, int statusCode = StatusCodes.Status400BadRequest)
    {
        var list = ex.Errors?
            .Select(e => new Error { key = e.PropertyName, message = e.ErrorMessage, severity = default })
            .ToList() ?? new List<Error>();

        var result = new ResultModel<TData>();
        result.Error(list, statusCode, title, message);
        return result;
    }

    public static ResultModel<TData> FromException<TData>(Exception ex, int statusCode = StatusCodes.Status500InternalServerError, bool includeFull = false)
    {
        var error = new Error
        {
            key = ex.GetType().Name,
            message = includeFull ? ex.ToString() : ex.Message,
            severity = default
        };
        var result = new ResultModel<TData>();
        result.Error(new List<Error> { error }, statusCode);
        return result;
    }

    /// <summary>
    /// Helper to create ResultModel without generic parameter (object).
    /// </summary>
    public static ResultModel<object> Obj(object? data, int httpStatus = StatusCodes.Status200OK, string? message = null, string? title = null)
    {
        return new ResultModel<object>
        {
            data = data,
            status_code = httpStatus,
            message = message,
            title = title
        };
    }
}
