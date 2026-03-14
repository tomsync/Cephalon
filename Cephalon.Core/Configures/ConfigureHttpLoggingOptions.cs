//using Cephalon.Core.Models.Settings;
//using Microsoft.AspNetCore.HttpLogging;
//using Microsoft.Extensions.Configuration;
//using Microsoft.Extensions.Options;
//using System;
//using System.Collections.Generic;
//using System.Text;

//namespace Cephalon.Core.Configures;

//public sealed class ConfigureHttpLoggingOptions : IConfigureOptions<HttpLoggingOptions>
//{
//    private readonly IConfiguration _configuration;

//    public ConfigureHttpLoggingOptions(IConfiguration configuration)
//    {
//        _configuration = configuration;
//    }

//    public void Configure(HttpLoggingOptions options)
//    {
//        var httpLoggingConfig = new HttpLoggingSettings(_configuration);
//        options.LoggingFields = httpLoggingConfig.GetHttpLoggingFields();

//        options.RequestBodyLogLimit = httpLoggingConfig.RequestBodyLogLimit > 0
//            ? httpLoggingConfig.RequestBodyLogLimit
//            : 4096;
//        options.ResponseBodyLogLimit = httpLoggingConfig.ResponseBodyLogLimit > 0
//            ? httpLoggingConfig.ResponseBodyLogLimit
//            : 4096;

//        options.CombineLogs = httpLoggingConfig.CombineLogs;
//        foreach (var header in httpLoggingConfig.HeadersToRemove ?? Enumerable.Empty<string>())
//        {
//            options.RequestHeaders.Remove(header);
//        }

//        // เพิ่ม header ที่ต้องการให้ HttpLogging แสดงค่า
//        options.RequestHeaders.Add("X-Request-UserId");
//        options.RequestHeaders.Add("X-Request-UserRoles");
//        options.RequestHeaders.Add("X-Request-IP");
//        options.RequestHeaders.Add("X-Request-Authenticated");
//        options.RequestHeaders.Add("Referer");
//        options.RequestHeaders.Add("sec-ch-ua-platform");
//        options.RequestHeaders.Add("sec-ch-ua");
//        options.RequestHeaders.Add("sec-ch-ua-mobile");
//        options.RequestHeaders.Add("sec-fetch-site");
//        options.RequestHeaders.Add("sec-fetch-mode");
//        options.RequestHeaders.Add("sec-fetch-dest");
//        options.RequestHeaders.Add("priority");

//        foreach (var mediaType in httpLoggingConfig.TextMediaTypes ?? Enumerable.Empty<string>())
//        {
//            options.MediaTypeOptions.AddText(mediaType);
//        }

//        foreach (var mediaType in httpLoggingConfig.BinaryMediaTypes ?? Enumerable.Empty<string>())
//        {
//            try
//            {
//                options.MediaTypeOptions.AddBinary(mediaType);
//            }
//            catch (Exception ex)
//            {
//                Console.WriteLine($"Warning: Adding binary media type {mediaType} failed. {ex.Message}");
//            }
//        }
//    }
//}