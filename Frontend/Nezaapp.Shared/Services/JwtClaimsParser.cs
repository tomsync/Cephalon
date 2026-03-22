using System.Security.Claims;
using System.Text.Json;

namespace Nezaapp.Shared.Services;

internal static class JwtClaimsParser
{
    public static IReadOnlyList<Claim> Parse(string? accessToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
            return [];

        var segments = accessToken.Split('.');
        if (segments.Length < 2)
            return [];

        try
        {
            var payloadBytes = DecodeBase64Url(segments[1]);
            using var document = JsonDocument.Parse(payloadBytes);
            var claims = new List<Claim>();

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var value in property.Value.EnumerateArray())
                    {
                        claims.Add(new Claim(property.Name, value.ToString()));
                    }

                    continue;
                }

                claims.Add(new Claim(property.Name, property.Value.ToString()));
            }

            return claims;
        }
        catch (FormatException)
        {
            return [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var normalized = value
            .Replace('-', '+')
            .Replace('_', '/');

        return Convert.FromBase64String(
            normalized.PadRight(
                normalized.Length + ((4 - normalized.Length % 4) % 4),
                '='));
    }
}
