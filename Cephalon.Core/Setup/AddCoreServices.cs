using Cephalon.Core.Factory;
using Cephalon.Core.Middleware;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Setup.Middlewares;
using Cephalon.Extensions.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using System.Reflection;

namespace Cephalon.Core.Setup;

public static class AddCoreServices
{
    public static void AddCoreSystem(this WebApplicationBuilder builder, string[] args)
    {
        builder.AddConfigureFiles(args);
        builder.AddServerSettings();
        builder.Services.AddHttpContextAccessor();
        builder.AddLoggerServices();
        builder.Services.AddLocalizations();


        var configuration = builder.Configuration;
        builder.Services.AddControllers(options =>
        {
            options.Filters.Add<ExceptionWrappingFilter>();
            options.Filters.Add<ResponseWrappingFilter>();
        }).AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.PropertyNamingPolicy = null;
        });

        builder.Services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = InvalidModelStateResponseFactory.Create;
        });

        builder.AddAuthentication();
        builder.AddAbac();
        builder.AddOpenApi();
        builder.Services.AddEndpointsApiExplorer();
        builder.AddCompressionServices();
        builder.AddCacheServices();
        builder.AddOutbox();
    }
}
