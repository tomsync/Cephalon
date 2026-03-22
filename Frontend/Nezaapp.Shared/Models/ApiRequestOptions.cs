using System.Net.Http.Headers;

namespace Nezaapp.Shared.Models;

public sealed class ApiRequestOptions
{
    public ApiBearerMode BearerMode { get; init; } = ApiBearerMode.ServiceDefault;
    public AuthenticationHeaderValue? AuthenticationHeader { get; init; }
    public IReadOnlyDictionary<string, string>? Headers { get; init; }
    public bool? NoCache { get; init; }
    public bool RetryOnUnauthorizedWithRefresh { get; init; } = true;
    public string? ContentType { get; init; }

    public static ApiRequestOptions WithAuthenticatedBearer(bool retryOnUnauthorizedWithRefresh = true)
        => new()
        {
            BearerMode = ApiBearerMode.AuthenticatedUser,
            RetryOnUnauthorizedWithRefresh = retryOnUnauthorizedWithRefresh
        };

    public static ApiRequestOptions WithCustomBearer(
        string scheme,
        string parameter,
        bool retryOnUnauthorizedWithRefresh = false)
        => new()
        {
            BearerMode = ApiBearerMode.Custom,
            AuthenticationHeader = new AuthenticationHeaderValue(scheme, parameter),
            RetryOnUnauthorizedWithRefresh = retryOnUnauthorizedWithRefresh
        };

    public static ApiRequestOptions WithoutBearer()
        => new()
        {
            BearerMode = ApiBearerMode.None,
            RetryOnUnauthorizedWithRefresh = false
        };
}
