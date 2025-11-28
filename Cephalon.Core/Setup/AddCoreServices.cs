
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Cephalon.Core.Setup;

public static  class AddCoreServices
{
    public static void AddCoreSystem(this WebApplicationBuilder builder, string?[]? args)
    {
        var configuration = builder.Configuration;
        builder.Services.AddControllers();

        builder.AddAuthentication();
        builder.AddOpenApi();
    }
}
