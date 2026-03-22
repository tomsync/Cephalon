using Cephalon.Core.Setup.Middlewares;
using Cephalon.Core.Utilities;
using Cephalon.Extensions;
using Cephalon.Extensions.Models;
using Cephalon.Extensions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;

namespace Cephalon.Core.Setup;

public static class AddCoreApplications
{
    public static void UseCoreSystem(this WebApplication app)
    {
        app.MapServiceRuntimeEndpoints();

        app.UseExceptionHandler(errorApp =>
        {
            errorApp.Run(async context =>
            {
                var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
                if (exception is null)
                    return;

                context.Response.ContentType = "application/json";
                var body = ExceptionResultModelFactory.Create(exception);
                context.Response.StatusCode = ExceptionResultModelFactory.ResolveStatusCode(exception);
                await context.Response.WriteAsJsonAsync(body);
            });
        });

        app.UseCacheMiddleware();
        app.Services.UseLocalizations();
        app.UseLoggerServices();
        app.UseOpenApi();

        if (app.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
            app.UseForwardedHeaders();

        app.UseHttpsRedirection();
        app.UseConfiguredCors();
        app.UseMultiTenancy();
        app.UseAuthentication();
        app.UseStatusCodePages(async context =>
        {
            var http = context.HttpContext;
            var statusCode = http.Response.StatusCode;

            if (http.Response.HasStarted)
                return;

            if (http.Response.ContentLength.HasValue && http.Response.ContentLength.Value > 0)
                return;

            if (!string.IsNullOrEmpty(http.Response.ContentType))
                return;

            http.Response.ContentType = "application/json";

            var body = new ResultModel<object>
            {
                data = null!,
                status_code = statusCode,
                trace_id = AppEnvironment.Version + "x" + http.TraceIdentifier,
                errors =
                [
                    new Error
                    {
                        key = "NotFound",
                        message = "Service not found, please try again later",
                    }
                ]
            };

            await http.Response.WriteAsJsonAsync(body);
        });
        app.UseAuthorization();
    }
}
