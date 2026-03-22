using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Cephalon.Core.Utilities;
using Cephalon.Extensions.Models;

internal sealed class ResponseWrappingFilter : IAsyncResultFilter
{
    public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        // Only handle ObjectResult / JsonResult (fast path)
        if (context.Result is ObjectResult objectResult)
        {
            // File/stream/empty/etc should not be wrapped
            if (IsSkippableObjectResult(objectResult))
                return next();

            var currentValue = objectResult.Value;

            // If already wrapped, try to apply provided status_code to HTTP response and skip wrapping
            if (ResultModelRuntimeInspector.IsAlreadyWrapped(currentValue))
            {
                if (ResultModelRuntimeInspector.TryExtractStatusCode(currentValue, out var providedStatus))
                {
                    // If the ObjectResult has no explicit StatusCode, apply providedStatus.
                    if (!objectResult.StatusCode.HasValue)
                    {
                        objectResult.StatusCode = providedStatus;
                        context.HttpContext.Response.StatusCode = providedStatus;
                    }
                    else
                    {
                        // Ensure HttpContext reflects ObjectResult.StatusCode
                        context.HttpContext.Response.StatusCode = objectResult.StatusCode.Value;
                    }
                }

                return next();
            }

            // Not wrapped -> wrap and set status from ObjectResult.StatusCode (or current response)
            var status = objectResult.StatusCode ?? context.HttpContext.Response.StatusCode;
            objectResult.Value = new ResultModel<object>
            {
                data = currentValue,
                status_code = status
            };

            // Ensure declared type is object so serializer doesn't use previously declared type metadata
            objectResult.DeclaredType = typeof(object);
        }
        else if (context.Result is JsonResult jsonResult)
        {
            // JsonResult may contain an already-wrapped object (ResultModel)
            if (ResultModelRuntimeInspector.IsAlreadyWrapped(jsonResult.Value))
            {
                if (ResultModelRuntimeInspector.TryExtractStatusCode(jsonResult.Value, out var providedStatus))
                {
                    if (!jsonResult.StatusCode.HasValue)
                    {
                        jsonResult.StatusCode = providedStatus;
                        context.HttpContext.Response.StatusCode = providedStatus;
                    }
                    else
                    {
                        context.HttpContext.Response.StatusCode = jsonResult.StatusCode.Value;
                    }
                }

                return next();
            }

            // Not wrapped -> wrap
            var status = context.HttpContext.Response.StatusCode;
            context.Result = new JsonResult(new ResultModel<object> { data = jsonResult.Value, status_code = status })
            {
                StatusCode = jsonResult.StatusCode
            };
        }

        return next();
    }

    private static bool IsSkippableObjectResult(ObjectResult r)
    {
        // If the result is null and status is 204 or 304, skip.
        if ((r.Value == null) && (r.StatusCode == StatusCodes.Status204NoContent || r.StatusCode == StatusCodes.Status304NotModified))
            return true;

        // If it is a known file/stream type declared inside ObjectResult.Value, skip
        if (r.Value is FileResult || r.Value is PhysicalFileResult)
            return true;

        return false;
    }
}
