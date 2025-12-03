
using Cephalon.Core.Models.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Cephalon.Core.Setup;

public static  class AddCoreServices
{
    public static void AddCoreSystem(this WebApplicationBuilder builder, string[] args)
    {
        builder.Configuration.AddEnvironmentVariables().AddUserSecrets(Assembly.GetExecutingAssembly()).AddCommandLine(args);
        builder.AddServerSettings();
        var configuration = builder.Configuration;
        builder.Services.AddControllers();

        builder.AddAuthentication();
        builder.AddOpenApi();
    }

    public static void AddServerSettings(this WebApplicationBuilder builder)
    {
        var kestrelConfig = builder.Configuration.GetSection("Kestrel");
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = kestrelConfig.GetValue<bool>("AddServerHeader", true);

            //var ssl = kestrelConfig.GetValue<bool>("Https:Enabled", false);
            //if (ssl)
            //{
            //    options.ConfigureHttpsDefaults(httpsOptions =>
            //    {
            //        httpsOptions.SslProtocols = System.Security.Authentication.SslProtocols.Tls13
            //                                 | System.Security.Authentication.SslProtocols.Tls12;
            //        var cert = kestrelConfig.GetSection("Https:Certificate").Get<CertificateSettings>();
            //        if (cert != null && !string.IsNullOrEmpty(cert.Path))
            //        {
            //            var certificateManager = new CertificateManger(cert);
            //            httpsOptions.ServerCertificate = certificateManager.Get();
            //        }
            //    });
            //}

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
