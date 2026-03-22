using Cephalon.Extensions;
using Microsoft.AspNetCore.Builder;
using System.Reflection;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupConfigureFile
{
    public static void AddConfigureFiles(this WebApplicationBuilder builder, string[] args)
    {
        var entryAssembly = Assembly.GetEntryAssembly();
        AppEnvironment.EnvironmentName = builder.Environment.EnvironmentName;

        builder.Configuration.AddCephalonConfigurationFiles(
            builder.Environment.ContentRootPath,
            builder.Environment.EnvironmentName,
            entryAssembly,
            args);
    }
}
