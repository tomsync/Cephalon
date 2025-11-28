using Cephalon.Core.Setup;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

var builder = WebApplication.CreateBuilder(args);

builder.AddCoreSystem(args);

builder.Services.AddEndpointsApiExplorer();


var app = builder.Build();



if (app.Environment.IsDevelopment())
{
    app.MapOpenApi("/openapi/{documentName}.json").CacheOutput();

    app.MapScalarApiReference(options =>
    {
        options.Theme = ScalarTheme.Default;
        options
            .WithTitle("My SaaS API Docs")
            .WithOpenApiRoutePattern("/openapi/{documentName}.json")
            .AddDocument("v1", "Version 1", "openapi/v1.json", isDefault: true)
            .AddDocument("v2", "Version 2", "openapi/v2.json");
    });
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

await app.RunAsync();