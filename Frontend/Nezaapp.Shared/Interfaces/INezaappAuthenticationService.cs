using Microsoft.AspNetCore.Components.Authorization;
using Nezaapp.Shared.Models;
using System.Security.Claims;

namespace Nezaapp.Shared.Interfaces;

public interface INezaappAuthenticationService
{
    bool IsInitialized { get; }
    bool IsAuthenticated { get; }
    IdentitySessionResponse? CurrentSession { get; }
    ClaimsPrincipal CurrentPrincipal { get; }
    NezaappAuthenticationOptions Options { get; }

    event EventHandler? SessionChanged;

    Task EnsureInitializedAsync(CancellationToken cancellationToken = default);
    Task<AuthenticationState> GetAuthenticationStateAsync();
    Task<NezaappAuthenticationResult> LoginAsync(
        LoginIdentityRequest request,
        bool remember_me,
        CancellationToken cancellationToken = default);
    Task LogoutAsync(
        bool revoke_server_session = true,
        bool navigate_to_sign_in = false,
        CancellationToken cancellationToken = default);
    Task<bool> TryRefreshSessionAsync(
        bool user_initiated = false,
        CancellationToken cancellationToken = default);
    ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default);
    bool HasRole(string role);
    bool HasAttribute(string key, string? value = null);
}
