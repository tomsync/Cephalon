namespace Nezaapp.Shared.Models;

public sealed record SeoMetadata(
    string PageTitle,
    string Description,
    string Keywords,
    string CanonicalUrl,
    string ImageUrl,
    string Robots,
    string Type,
    string Locale,
    string SiteName,
    string? Author,
    string? TwitterSite,
    string? StructuredDataJson);
