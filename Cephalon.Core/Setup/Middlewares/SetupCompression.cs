using Cephalon.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.IO.Compression;
using System.Linq;

namespace Cephalon.Core.Setup.Middlewares;

internal static class SetupCompression
{
    private const string ResponseCompressOptionsSectionName = "ResponseCompressOptions";

    public static void AddCompressionServices(this WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(ResponseCompressOptionsSectionName);

        bool enableForHttps = section.GetValue("EnableForHttps", false);

        string[] extraMimeTypes = section.GetSection("MimeTypes").Get<string[]>() ?? ["application/json", "application/xml", "text/plain"];

        string levelSetting = section.GetValue("CompressionLevel",CompressionLevel.Fastest.ToString());
        var compressionLevel = ResolveCompressionLevel(
            levelSetting,
            (AppEnvironment.isDevelopment || AppEnvironment.isLocal) ? CompressionLevel.Fastest : CompressionLevel.Optimal);

        builder.Services.AddResponseCompression(options =>
        {
            options.EnableForHttps = enableForHttps;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(extraMimeTypes);
        });

        builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
        {
            options.Level = compressionLevel;
        });

        builder.Services.Configure<GzipCompressionProviderOptions>(options =>
        {
            options.Level = compressionLevel;
        });
    }

    private static CompressionLevel ResolveCompressionLevel(string? value, CompressionLevel fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        return Enum.TryParse<CompressionLevel>(value, ignoreCase: true, out var parsed)
            ? parsed
            : fallback;
    }
}
