using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Cephalon.Core.Setup.Middlewares;
using Cephalon.Extensions.Extensions;
using Cephalon.Extensions.Services;

namespace Cephalon.Core.Setup;

public static class AddCoreServices
{
    public static void AddCoreSystem(this WebApplicationBuilder builder, string[] args)
    {
        builder.AddConfigureFiles(args);
        builder.AddServerSettings();
        builder.Services.AddHttpContextAccessor();
        builder.AddServiceRuntime();
        builder.Services.AddSnowfake(builder.Configuration, builder.Environment);
        builder.AddMultiTenancy();
        builder.AddLoggerServices();
        builder.Services.AddLocalizations();
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.AddCephalonDefaults();
        });
        builder.Services.AddProblemDetails();
        builder.AddCorsServices();

        builder.AddAuthentication();
        builder.Services.AddAuthorization();
        builder.AddAbac();
        builder.AddOpenApi();
        builder.Services.AddEndpointsApiExplorer();
        builder.AddCompressionServices();
        builder.AddCacheServices();
        builder.AddOutbox();
        builder.AddRecordHistory();
    }
}
