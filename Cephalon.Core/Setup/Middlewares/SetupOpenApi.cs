using Cephalon.Core.Models.Settings;
using Cephalon.Core.Setup;
using Cephalon.Core.Transformers;
using Cephalon.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scalar.AspNetCore;
using System.Reflection;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupOpenApi
{
    private static OpenApiSettings _openApiSettings = new();
    private static OpenApiInfo _openApiInfo = new();

    public static void AddOpenApi(this IHostApplicationBuilder builder)
    {
        var openApiSettings = builder.Configuration.GetSection("OpenApi").Get<OpenApiSettings>() ?? new OpenApiSettings();
        var configuredApiVersions = builder.Configuration.GetConfiguredApiVersions()
            .Select(version => $"v{version}")
            .ToArray();

        if (configuredApiVersions.Length > 0)
            openApiSettings.ListVersions = configuredApiVersions;

        if (openApiSettings.ListVersions is null || openApiSettings.ListVersions.Length == 0)
            openApiSettings.ListVersions = ["v1"];

        if (string.IsNullOrWhiteSpace(openApiSettings.Version))
            openApiSettings.Version = openApiSettings.ListVersions.Last();

        _openApiSettings = openApiSettings;
        _openApiInfo = new OpenApiInfo
        {
            Title = openApiSettings.Title ?? "My API",
            Version = openApiSettings.Version,
            Contact = openApiSettings.Contact,
            License = openApiSettings.License,
            TermsOfService = openApiSettings.TermsOfService,
            Description = openApiSettings.Description
                ?? Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description
                ?? "Providing API allows applications to pull in rich data for easily display them in-app"
        };

        foreach (var apiVersion in openApiSettings.ListVersions)
        {
            builder.Services.AddOpenApi(apiVersion, options =>
            {
                options.ShouldInclude = description
                    => string.Equals(description.GroupName, apiVersion, StringComparison.OrdinalIgnoreCase);

                options.AddDocumentTransformer((document, context, cancellationToken) =>
                {
                    document.Info = new OpenApiInfo
                    {
                        Title = _openApiInfo.Title,
                        Description = _openApiInfo.Description,
                        Version = apiVersion,
                        TermsOfService = _openApiInfo.TermsOfService,
                        Contact = _openApiInfo.Contact,
                        License = _openApiInfo.License,
                        Extensions = _openApiInfo.Extensions
                    };

                    if (_openApiInfo.Version == apiVersion)
                    {
                        document.Info.Description += $"\n\n<code>This document is the default API documentation for version:{apiVersion.Replace("v", string.Empty)}</code>";
                    }

                    return Task.CompletedTask;
                });

                options.AddDocumentTransformer<SecuritySchemeTransformer>();
                if (openApiSettings.UseXmlComment)
                    options.AddDocumentTransformer<XmlCommentsDocumentTransformer>();
                options.AddDocumentTransformer<ResultModelDocumentTransformer>();
            });
        }
    }

    public static void UseOpenApi(this WebApplication app)
    {
        if (!_openApiSettings.Enabled)
            return;

        if (app.Environment.IsDevelopment()
            || string.Equals(app.Environment.EnvironmentName, AppEnvironment.Local, StringComparison.OrdinalIgnoreCase))
        {
            app.MapOpenApi("/openapi/{documentName}.json").CacheOutput();
            app.MapScalarApiReference(options =>
            {
                options.Theme = ScalarTheme.Default;
                options
                    .WithTitle(_openApiInfo.Title ?? "API Documentation")
                    .WithOpenApiRoutePattern("/openapi/{documentName}.json");

                foreach (var apiVersion in _openApiSettings.ListVersions)
                {
                    options.AddDocument(
                        apiVersion,
                        "Version " + apiVersion.Replace("v", string.Empty),
                        $"openapi/{apiVersion}.json",
                        isDefault: _openApiInfo.Version == apiVersion);
                }
            });
        }
    }
}
