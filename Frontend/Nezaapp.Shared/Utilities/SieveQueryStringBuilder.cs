using Cephalon.Extensions.Models;

namespace Nezaapp.Shared.Utilities;

internal static class SieveQueryStringBuilder
{
    public static string Build(string endpoint, SieveModel? sieve)
    {
        var normalized = (sieve ?? new SieveModel()).Normalize();
        var segments = new List<string>
        {
            $"page={Uri.EscapeDataString(normalized.page.ToString())}",
            $"page_size={Uri.EscapeDataString(normalized.page_size.ToString())}"
        };

        AppendIfHasValue(segments, "filters", normalized.filters);
        AppendIfHasValue(segments, "sorts", normalized.sorts);
        AppendIfHasValue(segments, "search", normalized.search);

        if (segments.Count == 0)
            return endpoint;

        var separator = endpoint.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        return $"{endpoint}{separator}{string.Join("&", segments)}";
    }

    private static void AppendIfHasValue(List<string> segments, string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        segments.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
    }
}
