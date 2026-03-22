using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Components.Authorization;
using Nezaapp.Shared.Interfaces;
using Nezaapp.Shared.Models;
using System.Security.Claims;

namespace Nezaapp.Shared.Services;

public sealed class NezaappAuthenticationStateProvider
    : AuthenticationStateProvider, INezaappAuthenticationService
{
    private static readonly ClaimsPrincipal s_anonymous = new(new ClaimsIdentity());

    private readonly ApiNezaService _apiNezaService;
    private readonly BrowserStorageService _browserStorageService;
    private readonly NezaappAuthenticationOptions _options;
    private readonly SemaphoreSlim _sessionGate = new(1, 1);

    private AuthenticationState _authenticationState = new(s_anonymous);
    private StoredIdentitySessionModel? _storedSession;
    private bool _isInitialized;

    public NezaappAuthenticationStateProvider(
        ApiNezaService apiNezaService,
        BrowserStorageService browserStorageService,
        NezaappAuthenticationOptions options)
    {
        _apiNezaService = apiNezaService;
        _browserStorageService = browserStorageService;
        _options = options;
    }

    public bool IsInitialized => _isInitialized;
    public bool IsAuthenticated => CurrentPrincipal.Identity?.IsAuthenticated == true;
    public IdentitySessionResponse? CurrentSession => _storedSession?.session;
    public ClaimsPrincipal CurrentPrincipal => _authenticationState.User;
    public NezaappAuthenticationOptions Options => _options;

    public event EventHandler? SessionChanged;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        await EnsureInitializedAsync();
        return _authenticationState;
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
            return;

        await _sessionGate.WaitAsync(cancellationToken);

        try
        {
            if (_isInitialized)
                return;

            _storedSession = await _browserStorageService.GetFirstAvailableAsync<StoredIdentitySessionModel>(
                _options.StorageKey,
                cancellationToken);

            if (_storedSession?.session is null)
            {
                SetAnonymous();
                _isInitialized = true;
                return;
            }

            if (IsRefreshExpired(_storedSession.session))
            {
                await ClearSessionCoreAsync(cancellationToken);
                _isInitialized = true;
                return;
            }

            ApplySession(_storedSession.session);

            if (IsAccessExpired(_storedSession.session))
                await TryRefreshSessionCoreAsync(cancellationToken);

            _isInitialized = true;
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    public async Task<NezaappAuthenticationResult> LoginAsync(
        LoginIdentityRequest request,
        bool remember_me,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);

        ResultModel<IdentitySessionResponse>? result = await _apiNezaService.LoginAsync(request, cancellationToken);
        if (!IsSuccessfulSessionResult(result))
        {
            return new NezaappAuthenticationResult(
                false,
                result?.message ?? "Unable to sign in.",
                result?.status_code,
                result?.data?.requires_two_factor == true);
        }

        await _sessionGate.WaitAsync(cancellationToken);

        try
        {
            _storedSession = new StoredIdentitySessionModel(
                result!.data,
                remember_me,
                DateTimeOffset.UtcNow);

            await PersistSessionCoreAsync(cancellationToken);
            ApplySession(result.data);
        }
        finally
        {
            _sessionGate.Release();
        }

        return new NezaappAuthenticationResult(true, "Signed in.");
    }

    public async Task LogoutAsync(
        bool revoke_server_session = true,
        bool navigate_to_sign_in = false,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);

        var refreshToken = _storedSession?.session.refresh_token;
        if (revoke_server_session && !string.IsNullOrWhiteSpace(refreshToken))
            await _apiNezaService.LogoutAsync(new LogoutIdentityRequest(refreshToken), cancellationToken);

        await _sessionGate.WaitAsync(cancellationToken);

        try
        {
            await ClearSessionCoreAsync(cancellationToken);
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    public async Task<bool> TryRefreshSessionAsync(
        bool user_initiated = false,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);

        await _sessionGate.WaitAsync(cancellationToken);

        try
        {
            return await TryRefreshSessionCoreAsync(cancellationToken);
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    public async ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return CurrentSession?.access_token;
    }

    public bool HasRole(string role)
        => !string.IsNullOrWhiteSpace(role)
            && CurrentPrincipal.IsInRole(role);

    public bool HasAttribute(string key, string? value = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var claims = CurrentPrincipal.FindAll(key);
        return value is null
            ? claims.Any()
            : claims.Any(claim => string.Equals(claim.Value, value, StringComparison.Ordinal));
    }

    private async Task<bool> TryRefreshSessionCoreAsync(CancellationToken cancellationToken)
    {
        if (_storedSession?.session is null || string.IsNullOrWhiteSpace(_storedSession.session.refresh_token))
            return false;

        if (IsRefreshExpired(_storedSession.session))
        {
            await ClearSessionCoreAsync(cancellationToken);
            return false;
        }

        var result = await _apiNezaService.RefreshTokenAsync(
            new RefreshIdentityTokenRequest(_storedSession.session.refresh_token),
            cancellationToken);

        if (!IsSuccessfulSessionResult(result))
        {
            if (result?.status_code is 401 or 403 || IsAccessExpired(_storedSession.session))
                await ClearSessionCoreAsync(cancellationToken);

            return false;
        }

        _storedSession = _storedSession with
        {
            session = result!.data,
            stored_at = DateTimeOffset.UtcNow
        };

        await PersistSessionCoreAsync(cancellationToken);
        ApplySession(result.data);
        return true;
    }

    private void ApplySession(IdentitySessionResponse session)
    {
        _authenticationState = new AuthenticationState(BuildPrincipal(session));
        NotifySessionChanged();
    }

    private async Task PersistSessionCoreAsync(CancellationToken cancellationToken)
    {
        if (_storedSession is null)
            return;

        var scope = _storedSession.remember_me
            ? BrowserStorageScope.Local
            : BrowserStorageScope.Session;

        await _browserStorageService.RemoveAsync(_options.StorageKey, cancellationToken);
        await _browserStorageService.SetAsync(_options.StorageKey, _storedSession, scope, cancellationToken);
    }

    private async Task ClearSessionCoreAsync(CancellationToken cancellationToken)
    {
        _storedSession = null;
        await _browserStorageService.RemoveAsync(_options.StorageKey, cancellationToken);
        SetAnonymous();
    }

    private void SetAnonymous()
    {
        _authenticationState = new AuthenticationState(s_anonymous);
        NotifySessionChanged();
    }

    private void NotifySessionChanged()
    {
        NotifyAuthenticationStateChanged(Task.FromResult(_authenticationState));
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    private static ClaimsPrincipal BuildPrincipal(IdentitySessionResponse session)
    {
        var claims = new Dictionary<string, Claim>(StringComparer.Ordinal);

        if (session.user is not null)
        {
            AddClaim(claims, new Claim(ClaimTypes.NameIdentifier, session.user.id.ToString()));
            AddClaim(claims, new Claim(ClaimTypes.Name, session.user.user_name));
            AddClaim(claims, new Claim(ClaimTypes.Email, session.user.email));
            AddClaim(claims, new Claim("display_name", session.user.display_name));

            foreach (var role in session.user.roles)
            {
                AddClaim(claims, new Claim(ClaimTypes.Role, role));
                AddClaim(claims, new Claim("role", role));
            }

            foreach (var claim in session.user.claims)
            {
                if (!string.IsNullOrWhiteSpace(claim.claim_type))
                    AddClaim(claims, new Claim(claim.claim_type, claim.claim_value ?? string.Empty));
            }
        }

        foreach (var claim in JwtClaimsParser.Parse(session.access_token))
        {
            AddClaim(claims, claim);
        }

        var identity = string.IsNullOrWhiteSpace(session.access_token)
            ? new ClaimsIdentity()
            : new ClaimsIdentity(claims.Values, "Bearer", ClaimTypes.Name, ClaimTypes.Role);

        return new ClaimsPrincipal(identity);
    }

    private static void AddClaim(IDictionary<string, Claim> claims, Claim claim)
    {
        var key = $"{claim.Type}\u001F{claim.Value}";
        if (!claims.ContainsKey(key))
            claims[key] = claim;
    }

    private static bool IsSuccessfulSessionResult(ResultModel<IdentitySessionResponse>? result)
    {
        return result is not null
            && result.status_code is >= 200 and < 300
            && !string.IsNullOrWhiteSpace(result.data?.access_token)
            && result.data.expires_at.HasValue;
    }

    private static bool IsAccessExpired(IdentitySessionResponse session)
        => session.expires_at.HasValue && session.expires_at.Value <= DateTimeOffset.UtcNow;

    private static bool IsRefreshExpired(IdentitySessionResponse session)
        => session.refresh_expires_at.HasValue && session.refresh_expires_at.Value <= DateTimeOffset.UtcNow;
}
