using Microsoft.AspNetCore.HttpLogging;
using Microsoft.Extensions.Configuration;
namespace Cephalon.Core.Models.Settings;

public sealed class HttpLoggingSettings
{
    public const string SettingSection = "HttpLogging";
    public bool Enabled { get; set; } = true;
    public bool LogAll { get; set; }
    public bool RequestHeaders { get; set; }
    public bool RequestBody { get; set; }
    public bool RequestMethod { get; set; }
    public bool ResponseBody { get; set; }
    public bool ResponseHeaders { get; set; }
    public bool ResponseTrailers { get; set; }
    public bool RequestTrailers { get; set; }
    public bool RequestQuery { get; set; }
    public bool RequestScheme { get; set; }
    public bool RequestPath { get; set; }
    public bool RequestPropertiesAndHeaders { get; set; }
    public bool RequestProtocol { get; set; }
    public bool Duration { get; set; }
    public bool Response { get; set; }
    public bool Request { get; set; }
    public bool RequestProperties { get; set; }
    public bool ResponseStatusCode { get; set; }
    public bool CombineLogs { get; set; } = true;
    public HashSet<string> HeadersToRemove { get; set; } = new HashSet<string>();
    public int RequestBodyLogLimit { get; set; } = 4096;
    public int ResponseBodyLogLimit { get; set; } = 4096;
    public IEnumerable<string> TextMediaTypes { get; set; } = new List<string>();
    public IEnumerable<string> BinaryMediaTypes { get; set; } = new List<string>();
    public IEnumerable<string> ExcludedPaths { get; set; } = new List<string>();

    

    public HttpLoggingSettings()
    {
    }
    public HttpLoggingSettings(IConfiguration config)
    {
        var httpLoggingSection = config.GetSection(SettingSection);
        httpLoggingSection.Bind(this);
    }

    public HttpLoggingFields GetHttpLoggingFields(IConfiguration? config = null)
    {
        if (config != null)
        {
            var httpLoggingSection = config.GetSection(SettingSection);
            httpLoggingSection.Bind(this);
        }

        var fields = HttpLoggingFields.None;
        if (LogAll) fields |= HttpLoggingFields.All;
        if (RequestHeaders) fields |= HttpLoggingFields.RequestHeaders;
        if (RequestBody) fields |= HttpLoggingFields.RequestBody;
        if (RequestMethod) fields |= HttpLoggingFields.RequestMethod;
        if (ResponseBody) fields |= HttpLoggingFields.ResponseBody;
        if (ResponseHeaders) fields |= HttpLoggingFields.ResponseHeaders;
        if (ResponseTrailers) fields |= HttpLoggingFields.ResponseTrailers;
        if (RequestTrailers) fields |= HttpLoggingFields.RequestTrailers;
        if (RequestQuery) fields |= HttpLoggingFields.RequestQuery;
        if (RequestScheme) fields |= HttpLoggingFields.RequestScheme;
        if (RequestPath) fields |= HttpLoggingFields.RequestPath;
        if (RequestPropertiesAndHeaders) fields |= HttpLoggingFields.RequestPropertiesAndHeaders;
        if (RequestProtocol) fields |= HttpLoggingFields.RequestProtocol;
        if (Duration) fields |= HttpLoggingFields.Duration;
        if (Response) fields |= HttpLoggingFields.Response;
        if (Request) fields |= HttpLoggingFields.Request;
        if (RequestProperties) fields |= HttpLoggingFields.RequestProperties;
        if (ResponseStatusCode) fields |= HttpLoggingFields.ResponseStatusCode;
        return fields;
    }
}