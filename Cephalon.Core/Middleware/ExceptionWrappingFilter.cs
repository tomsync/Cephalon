namespace Cephalon.Core.Middleware;

using Cephalon.Core.Utilities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

internal sealed class ExceptionWrappingFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var status = ExceptionResultModelFactory.ResolveStatusCode(context.Exception);
        var body = ExceptionResultModelFactory.Create(context.Exception);

        context.Result = new ObjectResult(body) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
