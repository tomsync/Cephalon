using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Reflection;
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
            if (IsAlreadyWrapped(currentValue))
            {
                if (TryExtractStatusCode(currentValue, out var providedStatus))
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
            if (IsAlreadyWrapped(jsonResult.Value))
            {
                if (TryExtractStatusCode(jsonResult.Value, out var providedStatus))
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

    private static bool IsAlreadyWrapped(object? value)
    {
        if (value is null) return false;

        // Fast check for ResultModel<T> declared in Core
        if (value is ResultModel<object>) return true;

        // If value is a JsonElement/primitive, treat as not wrapped
        if (value is System.Text.Json.JsonElement) return false;

        // If value is a dictionary that contains keys "status_code" or "data", treat as wrapped
        if (value is System.Collections.IDictionary dict)
        {
            foreach (var key in dict.Keys)
            {
                if (key is string s && (string.Equals(s, "status_code", StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(s, "data", StringComparison.OrdinalIgnoreCase)))
                    return true;
            }
            return false;
        }

        // If it's a generic ResultModel<T> from another assembly, consider it wrapped by name
        var t = value.GetType();
        if (t.IsGenericType)
        {
            var genericDef = t.GetGenericTypeDefinition();
            if (genericDef == typeof(ResultModel<>) ||
                string.Equals(genericDef.Name, "ResultModel`1", StringComparison.Ordinal) ||
                genericDef.FullName?.Contains("ResultModel") == true)
            {
                return true;
            }
        }

        // Reflection: check public readable properties quickly (no deep reflection)
        // avoid expensive reflection for primitives / system types
        if (t.IsPrimitive || t == typeof(string) || t.Namespace?.StartsWith("System") == true)
            return false;

        var props = t.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        for (int i = 0; i < props.Length; i++)
        {
            var n = props[i].Name;
            if (string.Equals(n, "status_code", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(n, "StatusCode", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(n, "statusCode", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(n, "data", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Extract the HTTP status code to apply from the returned object's status_code.
    /// Behavior:
    /// - If status_code is already a valid HTTP status (100-599) use it.
    /// - If it is a longer integer (like 520010), take the first 3 digits (520) and use that if valid.
    /// - If first-3 or whole value is not a valid HTTP status, fallback to false (caller keeps existing HTTP status).
    /// The returned status is applied to the HttpContext but the original ResultModel.status_code value is NOT modified.
    /// </summary>
    private static bool TryExtractStatusCode(object? value, out int statusCode)
    {
        statusCode = 0;
        if (value is null) return false;

        // IDictionary path (fast)
        if (value is System.Collections.IDictionary dict)
        {
            foreach (var key in dict.Keys)
            {
                if (key is string s && string.Equals(s, "status_code", StringComparison.OrdinalIgnoreCase))
                {
                    var val = dict[key];
                    if (HttpStatusPicker.TryPickHttpStatusFromRaw(val, out statusCode)) return true;
                }

                if (key is string s2 && string.Equals(s2, "StatusCode", StringComparison.OrdinalIgnoreCase))
                {
                    var val = dict[key];
                    if (HttpStatusPicker.TryPickHttpStatusFromRaw(val, out statusCode)) return true;
                }
            }
            return false;
        }

        // Reflection path: look for property named status_code / StatusCode / statusCode
        var t = value.GetType();
        var prop = t.GetProperty("status_code", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                ?? t.GetProperty("StatusCode", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                ?? t.GetProperty("statusCode", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);

        if (prop != null && prop.CanRead)
        {
            try
            {
                var raw = prop.GetValue(value);
                if (HttpStatusPicker.TryPickHttpStatusFromRaw(raw, out statusCode))
                    return true;
            }
            catch
            {
                // swallow
            }
        }
        return false;
    }
}