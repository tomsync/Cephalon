namespace Cephalon.Core.Middleware;

using Cephalon.Extensions;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

internal sealed class ExceptionWrappingFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var status = GetStatusCode(context);
        var includeDetails = AppEnvironment.isLocal || AppEnvironment.isDevelopment;
        var exceptionType = context.Exception.GetType();
        var exceptionTypeName = exceptionType.Name;
        var exceptionTypeFullName = exceptionType.FullName;

        var body = new ResultModel<object>
        {
            status_code = status,
            Errors = new List<Error>
            {
                new()
                {
                    key = exceptionTypeName,
                    message = context.Exception.Message
                }
            }
        };

        if(includeDetails)
        {
            if(context.Exception.StackTrace != null)
            {
                body.Errors.Add(new Error
                {
                    key = "StackTrace",
                    message = context.Exception.StackTrace ?? "No stack trace available."
                });
            }

            body.Errors.Add(new Error
            {
                key = "ExceptionType",
                message = exceptionTypeFullName ?? "Unknown exception type."
            });

            body.Errors.Add(new Error
            {
                key = "InnerExceptionType",
                message = context.Exception.InnerException?.GetType().FullName ?? "Unknown inner exception type."
            });

            body.Errors.Add(new Error
            {
                key = "Source",
                message = context.Exception.Source ?? "No source available."
            });


            body.Errors.Add(new Error
            {
                key = "TargetSite",
                message = context.Exception.TargetSite?.ToString() ?? "No target site available."
            });

            body.Errors.Add(new Error
            {
                key = "HResult",
                message = context.Exception.HResult.ToString()
            });


            body.Errors.Add(new Error
            {
                key = "HelpLink",
                message = context.Exception.HelpLink ?? "No help link available."
            });

            body.Errors.Add(new Error
            {
                key = "Data",
                message = context.Exception.Data != null ? string.Join(", ", context.Exception.Data) : "No data available."
            });
        }

        context.Result = new ObjectResult(body) { StatusCode = status };
        context.ExceptionHandled = true;
    }

    private static int GetStatusCode(ExceptionContext context)
    {
        var ex = context.Exception;

        return ex switch
        {
            OperationCanceledException => 499,
            ArgumentException => 400,
            UnauthorizedAccessException => 401,
            KeyNotFoundException => 404,
            TimeoutException => 504,
            HttpRequestException => 502,
            _ => 500
        };
    }
}