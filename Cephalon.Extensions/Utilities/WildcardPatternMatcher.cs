using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Cephalon.Extensions.Utilities;

public static class WildcardPatternMatcher
{
    private static readonly ConcurrentDictionary<string, Regex> _regexCache = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsMatch(string input, string pattern)
    {
        if (string.IsNullOrWhiteSpace(input) || string.IsNullOrWhiteSpace(pattern))
            return false;

        var normalizedInput = Normalize(input);
        var normalizedPattern = NormalizePattern(pattern);

        if (!normalizedPattern.Contains('*'))
            return string.Equals(normalizedInput, normalizedPattern, StringComparison.OrdinalIgnoreCase);

        var regex = _regexCache.GetOrAdd(normalizedPattern, static value =>
        {
            var regexPattern = "^" + Regex.Escape(value).Replace("\\*", ".*") + "$";
            return new Regex(regexPattern, RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        });

        return regex.IsMatch(normalizedInput);
    }

    public static bool IsAnyMatch(string input, IEnumerable<string> patterns)
    {
        if (patterns is null)
            return false;

        foreach (var pattern in patterns)
        {
            if (IsMatch(input, pattern))
                return true;
        }

        return false;
    }

    private static string Normalize(string value)
        => value.Trim().Replace('\\', '/');

    private static string NormalizePattern(string pattern)
    {
        var normalizedPattern = Normalize(pattern);
        return normalizedPattern.EndsWith("/", StringComparison.Ordinal)
            ? normalizedPattern + "*"
            : normalizedPattern;
    }
}
