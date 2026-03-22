namespace Nezaapp.Shared.Models;

public sealed record SeoPageDefinition(
    string? Title = null,
    string? Description = null,
    string? Keywords = null,
    string? CanonicalPath = null,
    string? ImagePath = null,
    string Type = "website",
    bool NoIndex = false,
    string? StructuredDataJson = null);
