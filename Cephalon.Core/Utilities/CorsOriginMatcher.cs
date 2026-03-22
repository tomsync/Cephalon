using Cephalon.Extensions.Utilities;

namespace Cephalon.Core.Utilities;

internal static class CorsOriginMatcher
{
    public static Func<string, bool> BuildPredicate(IEnumerable<string>? allowedOrigins)
    {
        if (ContainsGlobalWildcard(allowedOrigins))
            return static origin => IsValidOrigin(origin, out _);

        var patterns = allowedOrigins?
            .Select(CorsOriginPattern.TryParse)
            .OfType<CorsOriginPattern>()
            .ToArray()
            ?? [];

        if (patterns.Length == 0)
            return static _ => false;

        return origin => IsOriginAllowed(origin, patterns);
    }

    internal static bool IsOriginAllowed(string? origin, IEnumerable<string>? allowedOrigins)
    {
        if (ContainsGlobalWildcard(allowedOrigins))
            return IsValidOrigin(origin, out _);

        return IsOriginAllowed(
            origin,
            allowedOrigins?
                .Select(CorsOriginPattern.TryParse)
                .OfType<CorsOriginPattern>()
                .ToArray()
            ?? []);
    }

    private static bool IsOriginAllowed(string? origin, IReadOnlyList<CorsOriginPattern> patterns)
    {
        if (!IsValidOrigin(origin, out var originUri) || patterns.Count == 0)
            return false;

        foreach (var pattern in patterns)
        {
            if (pattern.IsMatch(originUri))
                return true;
        }

        return false;
    }

    private static bool ContainsGlobalWildcard(IEnumerable<string>? allowedOrigins)
        => allowedOrigins?.Any(static origin => string.Equals(origin?.Trim(), "*", StringComparison.Ordinal)) == true;

    private static bool IsValidOrigin(string? origin, out Uri originUri)
    {
        originUri = default!;

        if (string.IsNullOrWhiteSpace(origin))
            return false;

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var parsedOriginUri))
            return false;

        originUri = parsedOriginUri;
        return !string.IsNullOrWhiteSpace(originUri.Host);
    }

    private static int FindAuthorityTerminator(string value)
    {
        var slashIndex = value.IndexOf('/');
        var queryIndex = value.IndexOf('?');
        var fragmentIndex = value.IndexOf('#');

        var indexes = new[] { slashIndex, queryIndex, fragmentIndex }
            .Where(index => index >= 0)
            .ToArray();

        return indexes.Length == 0 ? -1 : indexes.Min();
    }

    private static string NormalizeHost(string host)
        => host.Trim().Trim('[', ']').Trim().TrimEnd('.').ToLowerInvariant();

    private static bool IsValidScheme(string scheme)
    {
        if (string.IsNullOrWhiteSpace(scheme))
            return false;

        if (!char.IsLetter(scheme[0]))
            return false;

        for (var i = 1; i < scheme.Length; i++)
        {
            var ch = scheme[i];
            if (!char.IsLetterOrDigit(ch) && ch is not '+' and not '-' and not '.')
                return false;
        }

        return true;
    }

    private sealed record CorsOriginPattern(
        string? Scheme,
        bool HasScheme,
        string HostPattern,
        int? Port,
        bool HasPort)
    {
        public static CorsOriginPattern? TryParse(string? pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern))
                return null;

            var candidate = pattern.Trim();
            string? scheme = null;
            var hasScheme = false;

            var schemeSeparatorIndex = candidate.IndexOf("://", StringComparison.Ordinal);
            if (schemeSeparatorIndex >= 0)
            {
                var rawScheme = candidate[..schemeSeparatorIndex].Trim();
                if (string.IsNullOrWhiteSpace(rawScheme))
                    return null;

                if (!string.Equals(rawScheme, "*", StringComparison.Ordinal))
                {
                    if (!IsValidScheme(rawScheme))
                        return null;

                    scheme = rawScheme.ToLowerInvariant();
                    hasScheme = true;
                }

                candidate = candidate[(schemeSeparatorIndex + 3)..];
            }

            var authorityEndIndex = FindAuthorityTerminator(candidate);
            if (authorityEndIndex >= 0)
                candidate = candidate[..authorityEndIndex];

            candidate = candidate.Trim();
            if (string.IsNullOrWhiteSpace(candidate))
                return null;

            var host = candidate;
            int? port = null;
            var hasPort = false;

            if (candidate.StartsWith("[", StringComparison.Ordinal))
            {
                var closingBracketIndex = candidate.IndexOf(']');
                if (closingBracketIndex <= 0)
                    return null;

                host = candidate[1..closingBracketIndex];

                var remainder = candidate[(closingBracketIndex + 1)..].Trim();
                if (!string.IsNullOrEmpty(remainder))
                {
                    if (!remainder.StartsWith(":", StringComparison.Ordinal))
                        return null;

                    if (!int.TryParse(remainder[1..], out var parsedPort) || parsedPort is < 0 or > 65535)
                        return null;

                    port = parsedPort;
                    hasPort = true;
                }
            }
            else
            {
                var lastColonIndex = candidate.LastIndexOf(':');
                if (lastColonIndex > 0 && candidate.IndexOf(':') == lastColonIndex)
                {
                    var portCandidate = candidate[(lastColonIndex + 1)..].Trim();
                    if (int.TryParse(portCandidate, out var parsedPort) && parsedPort is >= 0 and <= 65535)
                    {
                        host = candidate[..lastColonIndex];
                        port = parsedPort;
                        hasPort = true;
                    }
                }
            }

            host = NormalizeHost(host);
            if (string.IsNullOrWhiteSpace(host))
                return null;

            return new CorsOriginPattern(scheme, hasScheme, host, port, hasPort);
        }

        public bool IsMatch(Uri origin)
        {
            if (HasScheme && !string.Equals(Scheme, origin.Scheme, StringComparison.OrdinalIgnoreCase))
                return false;

            var normalizedOriginHost = NormalizeHost(origin.IdnHost);
            if (!WildcardPatternMatcher.IsMatch(normalizedOriginHost, HostPattern))
                return false;

            if (HasPort)
                return origin.Port == Port;

            if (HasScheme)
                return origin.IsDefaultPort;

            return true;
        }
    }
}
