using System;
using System.Collections.Generic;
using System.Text;
using Cephalon.Extensions.Models;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace Cephalon.Extensions.Factory;

public static class ResultMetadataFactory
{
    /// <summary>
    /// Create a successful ResultModelMetadata with HTTP 200 by default.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> Ok<TData, TMeta>(TData data, TMeta metadata, string? message = null, string? title = null)
    {
        var baseResult = ResultModel.Ok(data, message, title);
        return ToMetadata(baseResult, metadata);
    }

    /// <summary>
    /// Create a successful ResultModelMetadata with HTTP 201 Created status.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> Created<TData, TMeta>(TData data, TMeta metadata, string? message = null, string? title = null)
    {
        var baseResult = ResultModel.Created(data, message, title);
        return ToMetadata(baseResult, metadata);
    }

    /// <summary>
    /// Create a ResultModelMetadata with custom status code.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> FromStatus<TData, TMeta>(TData data, TMeta metadata, int statusCode, string? message = null, string? title = null)
    {
        var baseResult = ResultModel.FromStatus(data, statusCode, message, title);
        return ToMetadata(baseResult, metadata);
    }

    /// <summary>
    /// Create a failed ResultModelMetadata with required metadata.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> Fail<TData, TMeta>(string message, TMeta metadata, int statusCode = StatusCodes.Status400BadRequest, IEnumerable<Error>? errors = null, string? title = null)
    {
        var baseResult = ResultModel.Fail<TData>(message, statusCode, errors, title);
        return ToMetadata(baseResult, metadata);
    }

    /// <summary>
    /// Create a failed ResultModelMetadata from validation exception with required metadata.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> FromValidation<TData, TMeta>(ValidationException ex, TMeta metadata, int statusCode = StatusCodes.Status400BadRequest)
    {
        var baseResult = ResultModel.FromValidation<TData>(ex, statusCode);
        return ToMetadata(baseResult, metadata);
    }

    /// <summary>
    /// Create a failed ResultModelMetadata from validation exception with custom title and message.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> FromValidation<TData, TMeta>(ValidationException ex, TMeta metadata, string? title = null, string? message = null, int statusCode = StatusCodes.Status400BadRequest)
    {
        var baseResult = ResultModel.FromValidation<TData>(ex, title, message, statusCode);
        return ToMetadata(baseResult, metadata);
    }

    /// <summary>
    /// Create a failed ResultModelMetadata from exception with required metadata.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> FromException<TData, TMeta>(Exception ex, TMeta metadata, int statusCode = StatusCodes.Status500InternalServerError, bool includeFull = false)
    {
        var baseResult = ResultModel.FromException<TData>(ex, statusCode, includeFull);
        return ToMetadata(baseResult, metadata);
    }

    /// <summary>
    /// Helper to create ResultModelMetadata with custom type and metadata.
    /// </summary>
    public static ResultModelMetadata<object, TMeta> Obj<TData, TMeta>(TData? data, TMeta metadata, int httpStatus = StatusCodes.Status200OK, string? message = null, string? title = null)
    {
        var baseResult = ResultModel.Obj(data, httpStatus, message, title);
        return ToMetadata(baseResult, metadata);
    }

    /// <summary>
    /// Convert ResultModel to ResultModelMetadata with metadata.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> ToMetadata<TData, TMeta>(ResultModel<TData> result, TMeta metadata)
    {
        return new ResultModelMetadata<TData, TMeta>
        {
            data = result.data,
            status_code = result.status_code,
            message = result.message,
            title = result.title,
            trace_id = result.trace_id,
            Errors = result.Errors,
            Metadata = metadata
        };
    }

    /// <summary>
    /// Extension method to add metadata to existing ResultModel.
    /// </summary>
    public static ResultModelMetadata<TData, TMeta> WithMetadata<TData, TMeta>(this ResultModel<TData> result, TMeta metadata)
    {
        return ToMetadata(result, metadata);
    }
}
