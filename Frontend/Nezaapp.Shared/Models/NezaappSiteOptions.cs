using Microsoft.Extensions.Configuration;

namespace Nezaapp.Shared.Models;

public sealed class NezaappSiteOptions
{
    [ConfigurationKeyName("site_name")]
    public string SiteName { get; set; } = "Nezaapp";

    [ConfigurationKeyName("default_title")]
    public string DefaultTitle { get; set; } = "Nezaapp Frontend";

    [ConfigurationKeyName("title_separator")]
    public string TitleSeparator { get; set; } = " | ";

    [ConfigurationKeyName("default_description")]
    public string DefaultDescription { get; set; } = "Modular Blazor WebAssembly foundation with shared MudBlazor layouts and SEO helpers.";

    [ConfigurationKeyName("default_keywords")]
    public string DefaultKeywords { get; set; } = "Nezaapp, Blazor WebAssembly, MudBlazor, SaaS";

    [ConfigurationKeyName("default_image")]
    public string DefaultImage { get; set; } = "/icon-512.png";

    [ConfigurationKeyName("base_url")]
    public string? BaseUrl { get; set; }

    [ConfigurationKeyName("locale")]
    public string Locale { get; set; } = "th_TH";

    [ConfigurationKeyName("author")]
    public string? Author { get; set; } = "Nezaapp Team";

    [ConfigurationKeyName("twitter_site")]
    public string? TwitterSite { get; set; }
}
