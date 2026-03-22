using Cephalon.Core.Models.Settings;
using Cephalon.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupServer
{
    public static void AddServerSettings(this WebApplicationBuilder builder)
    {
        var errorDetails = builder.Configuration.GetValue<bool>("ErrorDetails");
        AppEnvironment.SetSystemEnvironment("ErrorDetails", errorDetails.ToString());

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

        var reverseProxy = builder.Configuration.GetSection(ReverseProxySettings.SectionName).Get<ReverseProxySettings>();
        if (reverseProxy is null || !reverseProxy.Enabled)
            return;

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedHost;
            options.RequireHeaderSymmetry = reverseProxy.RequireHeaderSymmetry;

            if (reverseProxy.ForwardLimit > 0)
                options.ForwardLimit = reverseProxy.ForwardLimit;

            foreach (var knownProxy in reverseProxy.KnownProxies)
            {
                if (IPAddress.TryParse(knownProxy, out var address))
                    options.KnownProxies.Add(address);
            }

            foreach (var knownNetwork in reverseProxy.KnownNetworks)
            {
                var parts = knownNetwork.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length != 2
                    || !IPAddress.TryParse(parts[0], out var prefix)
                    || !int.TryParse(parts[1], out var prefixLength))
                {
                    continue;
                }

                options.KnownIPNetworks.Add(new System.Net.IPNetwork(prefix, prefixLength));
            }
        });
    }
}
