using Microsoft.AspNetCore.Components;
using Nezaapp.Shared.Models;

namespace Nezaapp.Shared.Services;

public sealed class SeoMetadataService(
    NavigationManager navigationManager,
    NezaappSiteOptions siteOptions)
{
    public SeoMetadata Build(SeoPageDefinition pageDefinition)
    {
        var baseUri = ResolveBaseUri();
        var title = string.IsNullOrWhiteSpace(pageDefinition.Title)
            ? siteOptions.DefaultTitle
            : $"{pageDefinition.Title}{siteOptions.TitleSeparator}{siteOptions.SiteName}";
        var description = pageDefinition.Description ?? siteOptions.DefaultDescription;
        var keywords = pageDefinition.Keywords ?? siteOptions.DefaultKeywords;
        var canonicalUrl = ResolveUrl(pageDefinition.CanonicalPath, baseUri, includeCurrentPathWhenMissing: true);
        var imageUrl = ResolveUrl(pageDefinition.ImagePath ?? siteOptions.DefaultImage, baseUri);
        var robots = pageDefinition.NoIndex ? "noindex,nofollow" : "index,follow,max-image-preview:large";

        return new SeoMetadata(
            PageTitle: title,
            Description: description,
            Keywords: keywords,
            CanonicalUrl: canonicalUrl,
            ImageUrl: imageUrl,
            Robots: robots,
            Type: pageDefinition.Type,
            Locale: siteOptions.Locale,
            SiteName: siteOptions.SiteName,
            Author: siteOptions.Author,
            TwitterSite: siteOptions.TwitterSite,
            StructuredDataJson: pageDefinition.StructuredDataJson);
    }

    private Uri ResolveBaseUri()
    {
        if (!string.IsNullOrWhiteSpace(siteOptions.BaseUrl))
        {
            return EnsureTrailingSlash(new Uri(siteOptions.BaseUrl, UriKind.Absolute));
        }

        return EnsureTrailingSlash(new Uri(navigationManager.BaseUri, UriKind.Absolute));
    }

    private string ResolveUrl(string? pathOrUrl, Uri baseUri, bool includeCurrentPathWhenMissing = false)
    {
        if (string.IsNullOrWhiteSpace(pathOrUrl))
        {
            if (!includeCurrentPathWhenMissing)
            {
                return baseUri.ToString();
            }

            var currentUri = new Uri(navigationManager.Uri, UriKind.Absolute);
            return currentUri.GetLeftPart(UriPartial.Path);
        }

        if (Uri.TryCreate(pathOrUrl, UriKind.Absolute, out var absoluteUri))
        {
            return absoluteUri.ToString();
        }

        return new Uri(baseUri, pathOrUrl.TrimStart('/')).ToString();
    }

    private static Uri EnsureTrailingSlash(Uri uri)
    {
        var builder = new UriBuilder(uri);
        if (!builder.Path.EndsWith('/'))
        {
            builder.Path = $"{builder.Path}/";
        }

        return builder.Uri;
    }
}
