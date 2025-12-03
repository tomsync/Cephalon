using Microsoft.OpenApi;
using Scalar.AspNetCore;
using System;
using System.Collections.Generic;

namespace Cephalon.Core.Models.Settings;

public sealed class OpenApiSettings : OpenApiInfo
{
    public bool Enabled { get; set; } = true;
    public bool UseXmlComment { get; set; } = true;
    public string DocumentName { get; set; } = "v1";
    public string RoutePattern { get; set; } = "/openapi/{documentName}.json";
    public string[] ListVersions { get; set; } = Array.Empty<string>(); // [v1,v2]
    public bool IncludeSecurity { get; set; } = true;
    public List<OpenApiServerSettings> Servers { get; set; } = new();
    public ScalarSettings Scalar { get; set; } = new();

    public IEnumerable<OpenApiSecurityScheme> SecuritySchemes { get; set; }
}


public sealed class OpenApiServerSettings
{
    public string Url { get; set; } = "";
    public string? Description { get; set; }
}


public sealed class ScalarSettings
{
    public bool Enabled { get; set; } = true;
    public string RoutePattern { get; set; } = "/scalar";
    public string? Title { get; set; }
    public ScalarTheme Theme { get; set; } = ScalarTheme.Default;
    public string? BaseUrl { get; set; }
}
