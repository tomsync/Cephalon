using Cephalon.Core.Models.Settings;
using Cephalon.Core.Setup.Middlewares;
using Cephalon.Core.Transformers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OpenApi.Generated;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using System.Reflection;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupOpenApi
{
    private static OpenApiSettings _openApiSettings;
    private static OpenApiInfo _openApiInfo;

    //--->>
    //--->>-----------------------------------| Register Services |------------------------------------------------------------>>
    //------------------------------------------------------------------------------------------------------------------------->>
    public static void AddOpenApi(this IHostApplicationBuilder builder)
    {

        var openApiSettings = builder.Configuration.GetSection("OpenApi").Get<OpenApiSettings>();
        if(openApiSettings == null)
        {
            openApiSettings = new OpenApiSettings();
        }

        if (openApiSettings.ListVersions is null || openApiSettings.ListVersions.Length == 0)
        {
            openApiSettings.ListVersions = new string[] { "v1" };
        }

        _openApiSettings = openApiSettings;
        if (_openApiSettings.Enabled)
        {
            _openApiInfo = new OpenApiInfo
            {
                Title = (openApiSettings.Title ?? "My API"),
                Version = openApiSettings.Version ?? "v1",
                Contact = openApiSettings.Contact,
                License = openApiSettings.License,
                TermsOfService = openApiSettings.TermsOfService,
                Description = openApiSettings.Description ?? Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? "Providing API allows applications to pull in rich data for easily display them in-app"
            };
            foreach (var apiVersion in openApiSettings.ListVersions)
            {
                builder.Services.AddOpenApi(apiVersion, options =>
                {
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
                    //options.AddSchemaTransformer(new XmlCommentSchemaTransformer());
                    //options.AddOperationTransformer(new XmlCommentOperationTransformer());
                    if (openApiSettings.UseXmlComment)
                    {
                        options.AddDocumentTransformer<XmlCommentsDocumentTransformer>();
                    }
                });
            }
        }
        else
        {
            foreach (var apiVersion in openApiSettings.ListVersions)
            {
                builder.Services.AddOpenApi(apiVersion, options => { /* intentionally empty */ });
            }
        }
    }

    //--->>
    //--->>-----------------------------------| Configure Middleware |--------------------------------------------------------->>
    //------------------------------------------------------------------------------------------------------------------------->>
    public static void UseOpenApi(this WebApplication app)
    {
        if (!_openApiSettings.Enabled)
        {
            return;
        }
        
        var configuration = app.Configuration;
        if (app.Environment.IsDevelopment())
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
                    options.AddDocument(apiVersion, "Version "+ apiVersion.Replace("v",string.Empty), $"openapi/{apiVersion}.json", isDefault: _openApiInfo.Version == apiVersion);
                }
            });
        }
    }
}
