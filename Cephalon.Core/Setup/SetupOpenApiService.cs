using Cephalon.Core.Models.Settings;
using Cephalon.Core.Transformers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace Cephalon.Core.Setup;

internal static class SetupOpenApiService
{
    public static void AddOpenApi(this IHostApplicationBuilder builder)
    {

        var openApiSettings = builder.Configuration.GetSection("OpenApi").Get<OpenApiSettings>();
        if(openApiSettings == null)
        {
            openApiSettings = new OpenApiSettings();
        }

        var openApi = new OpenApiInfo
        {
            Title = openApiSettings.Title ?? "My API",
            Version = openApiSettings.Version ?? "v1",
            Description = openApiSettings.Description ?? Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? "API Description"
        };

        if(openApiSettings.ListVersions is null || openApiSettings.ListVersions.Length == 0)
        {
            openApiSettings.ListVersions = new string[] { "v1" };
        }

        foreach (var apiDocs in openApiSettings.ListVersions)
        {
            builder.Services.AddOpenApi(apiDocs, options =>
            {
                options.AddDocumentTransformer((document, context, cancellationToken) =>
                {
                    openApi.Version = apiDocs;
                    document.Info = openApi;
                    return Task.CompletedTask;
                });
                options.AddDocumentTransformer<SecuritySchemeTransformer>();
                options.AddDocumentTransformer<XmlCommentsDocumentTransformer>();
            });
        }
    }
}
