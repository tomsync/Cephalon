using Microsoft.AspNetCore.Http;
using Serilog;
using Cephalon.Core.Middleware;
using Microsoft.Extensions.Configuration;
using Cephalon.Extensions;

namespace Cephalon.Core.Enricher;

/// <summary>
/// Provides utility methods for enriching diagnostic contexts with HTTP request and environment information for logging
/// and telemetry purposes.
/// </summary>
/// <remarks>This class is intended to be used in web applications to supplement diagnostic data with details such
/// as client IP address, user identifier, request and response bodies, and selected request headers. The enrichment is
/// configurable via an <see cref="IConfigurationSection"/> to allow flexible inclusion of relevant data. All members
/// are static and thread-safe.</remarks>
public static class RequestDiagnosticContextEnricher
{
    /// <summary>
    /// Specifies the name of the configuration section used for HTTP logging settings.
    /// </summary>
    public const string ConfigurationSectionName = "HttpLogging";

    /// <summary>
    /// Provides the default message template for logging HTTP request and response information.
    /// </summary>
    /// <remarks>The template includes placeholders for the HTTP method, request path, response status code,
    /// and elapsed time in milliseconds. Placeholders should be replaced with actual values when formatting log
    /// messages.</remarks>
    public const string MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";


    /// <summary>
    /// Enriches the diagnostic context with additional request and environment information based on the specified
    /// configuration settings section name <code>HttpLogging:{..}</code> in configuration file.
    /// </summary>
    /// <remarks>Properties such as environment name, client IP address, user identifier, selected request
    /// headers, and request or response bodies are conditionally added to the diagnostic context depending on the
    /// configuration. This method does not perform enrichment if either the diagnostic context or HTTP context is
    /// null.</remarks>
    /// <param name="diag">The diagnostic context to which enriched properties will be added. Cannot be null.</param>
    /// <param name="ctx">The HTTP context containing request and user information. Cannot be null.</param>
    /// <param name="configuration">The configuration section that determines which properties and headers are included in the diagnostic context, config section named <code>HttpLogging</code> in configuration file</param>
    public static void Enrich(IDiagnosticContext diag, HttpContext ctx, IConfigurationSection configuration)
    {
        if (diag is null || ctx is null) return;

        diag.Set("Environment", AppEnvironment.EnvironmentName);

        if (configuration.GetValue<bool>("ClientIp"))
        {
            var ip = ctx.Request.Headers["X-Forwarded-For"].FirstOrDefault() ?? ctx.Connection?.RemoteIpAddress?.ToString();
            diag.Set("ClientIp", ip);
        }

        if (configuration.GetValue<bool>("UserId"))
        {
            var userId = ctx.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                     ?? ctx.User?.FindFirst("sub")?.Value;
            diag.Set("UserId", userId);
        }

        var includedHeaders = configuration.GetSection("IncludeHeaders").Get<string[]>() ?? Array.Empty<string>();
        foreach (var headerName in includedHeaders)
        {
            diag.Set(headerName, ctx.Request.Headers[headerName].ToString());
        }        

        if (configuration.GetValue<bool>("RequestBody"))
        {
            if (ctx.Items.TryGetValue(CaptureHttpBodiesMiddleware.RequestBodyItemKey, out var reqObj)) // && reqObj is string resBody)
            {
                diag.Set("RequestBody", reqObj);
            }
        }

        if (configuration.GetValue<bool>("ResponseBody"))
        {
            if (ctx.Items.TryGetValue(CaptureHttpBodiesMiddleware.ResponseBodyItemKey, out var resObj)) // && resObj is string resBody)
            {
                diag.Set("ResponseBody", resObj);
            }
        }
    }
}