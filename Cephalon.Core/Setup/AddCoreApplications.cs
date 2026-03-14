using Cephalon.Core.Enricher;
using Cephalon.Core.Middleware;
using Cephalon.Core.Models;
using Cephalon.Core.Setup.Middlewares;
using Cephalon.Extensions;
using Cephalon.Extensions.Models;
using Cephalon.Extensions.Resources;
using Cephalon.Extensions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Text;

namespace Cephalon.Core.Setup;

public static class AddCoreApplications
{
    public static void UseCoreSystem(this WebApplication app)
    {
        app.UseCacheMiddleware();
        app.Services.UseLocalizations();
        app.UseLoggerServices();
        app.UseOpenApi();

        app.UseHttpsRedirection();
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
                Errors = new List<Error>
                {
                    new Error
                    {
                        key = "NotFound",
                        message = "Service not found, please try again later",
                    }
                }
            };
            await http.Response.WriteAsJsonAsync(body);
        });
        app.UseAuthorization();

        app.MapControllers();

        

    }
}
