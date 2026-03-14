using Cephalon.Core.Models.Settings;
using Cephalon.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupServer
{
    public static void AddServerSettings(this WebApplicationBuilder builder)
    {
        ///--------------------------------------------------------
        var errorDetails = builder.Configuration.GetValue<bool>("ErrorDetails");
        AppEnvironment.SetSystemEnvironment("ErrorDetails", errorDetails.ToString());


        ///------ Configure Kestrel Server
        var kestrelConfig = builder.Configuration.GetSection("Kestrel");
        builder.WebHost.ConfigureKestrel((context, options) =>
        {
            options.Configure(context.Configuration.GetSection("Kestrel"));
            options.AddServerHeader = kestrelConfig.GetValue("AddServerHeader", false);
        });

        var hsts = kestrelConfig.GetSection("Hsts").Get<HstsSettings>();
        if (hsts is not null && hsts.Enabled)
        {
            builder.Services.AddHsts(options =>
            {
                options.MaxAge = TimeSpan.FromDays(hsts.MaxAgeInDays);
                options.IncludeSubDomains = hsts.IncludeSubDomains;
                options.Preload = hsts.Preload;
            });
        }
    }


}
