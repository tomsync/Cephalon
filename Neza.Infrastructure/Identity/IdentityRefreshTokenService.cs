using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Snowfake.ix;
using System.Security.Cryptography;
using System.Text.Json;

namespace Neza.Infrastructure.Identity;

public sealed class IdentityRefreshTokenService : IIdentityRefreshTokenService
{
    private const string LoginProviderName = "nezaapp.identity";
    private const string RefreshTokenNamePrefix = "refresh_token:";

    private static readonly JsonSerializerOptions s_jsonSerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly WriteDbContext _dbContext;
    private readonly JwtSettings _jwtSettings;
    private readonly TimeProvider _timeProvider;
    private readonly ITenantContextAccessor? _tenantContextAccessor;

    public IdentityRefreshTokenService(
        WriteDbContext dbContext,
        IOptions<JwtSettings> jwtOptions,
        TimeProvider timeProvider,
        ITenantContextAccessor? tenantContextAccessor = null)
    {
        _dbContext = dbContext;
        _jwtSettings = jwtOptions.Value;
        _timeProvider = timeProvider;
        _tenantContextAccessor = tenantContextAccessor;
    }

    public async Task<IdentityRefreshTokenGrant> IssueAsync(User user, CancellationToken cancellationToken)
    {
        var issuedAt = _timeProvider.GetUtcNow();
        var expiresAt = issuedAt.AddDays(Math.Max(1, _jwtSettings.RefreshTokenLifetimeDays));
        var sessionId = GuidGenerator.NewString("N");
        var secret = CreateSecret();

        _dbContext.Set<UserToken>().Add(new UserToken
        {
            tenant_id = user.tenant_id,
            user_id = user.id,
            login_provider = LoginProviderName,
            name = BuildTokenName(sessionId),
            value = JsonSerializer.Serialize(
                new RefreshTokenState(
                    token_hash: ComputeHash(secret),
                    security_stamp: user.security_stamp,
                    created_at: issuedAt,
                    expires_at: expiresAt),
                s_jsonSerializerOptions)
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new IdentityRefreshTokenGrant(
            user,
            ComposeRefreshToken(user.id.ToString(), sessionId, secret),
            expiresAt);
    }

    public async Task<IdentityRefreshTokenGrant?> RotateAsync(string refresh_token, CancellationToken cancellationToken)
    {
        var parsedToken = ParseRefreshToken(refresh_token);
        if (parsedToken is null || !SfidParser.TryParse<Sfid>(parsedToken.user_id, out var userId))
            return null;

        var user = await _dbContext.Set<User>()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.id == userId, cancellationToken);

        if (user is null)
            return null;

        var storedToken = await _dbContext.Set<UserToken>()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x => x.user_id == user.id
                    && x.login_provider == LoginProviderName
                    && x.name == BuildTokenName(parsedToken.session_id),
                cancellationToken);

        if (!IsTenantAllowed(storedToken?.tenant_id))
            return null;

        var tokenState = DeserializeTokenState(storedToken?.value);
        if (storedToken is null || tokenState is null)
            return null;

        var now = _timeProvider.GetUtcNow();
        if (tokenState.expires_at <= now || !string.Equals(tokenState.security_stamp, user.security_stamp, StringComparison.Ordinal))
        {
            _dbContext.Set<UserToken>().Remove(storedToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return null;
        }

        if (!SecretsMatch(parsedToken.secret, tokenState.token_hash))
            return null;

        var newSecret = CreateSecret();
        var newExpiresAt = now.AddDays(Math.Max(1, _jwtSettings.RefreshTokenLifetimeDays));

        storedToken.value = JsonSerializer.Serialize(
            tokenState with
            {
                token_hash = ComputeHash(newSecret),
                expires_at = newExpiresAt
            },
            s_jsonSerializerOptions);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new IdentityRefreshTokenGrant(
            user,
            ComposeRefreshToken(user.id.ToString(), parsedToken.session_id, newSecret),
            newExpiresAt);
    }

    public async Task RevokeAsync(string? refresh_token, CancellationToken cancellationToken)
    {
        var parsedToken = ParseRefreshToken(refresh_token);
        if (parsedToken is null || !SfidParser.TryParse<Sfid>(parsedToken.user_id, out var userId))
            return;

        var storedToken = await _dbContext.Set<UserToken>()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x => x.user_id == userId
                    && x.login_provider == LoginProviderName
                    && x.name == BuildTokenName(parsedToken.session_id),
                cancellationToken);

        if (storedToken is null || !IsTenantAllowed(storedToken.tenant_id))
            return;

        var tokenState = DeserializeTokenState(storedToken.value);
        if (tokenState is null || !SecretsMatch(parsedToken.secret, tokenState.token_hash))
            return;

        _dbContext.Set<UserToken>().Remove(storedToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private bool IsTenantAllowed(Sfid? tenantId)
    {
        var currentTenantId = _tenantContextAccessor?.Current.tenant_id;
        return !currentTenantId.HasValue || !tenantId.HasValue || tenantId.Value == currentTenantId.Value;
    }

    private static RefreshTokenState? DeserializeTokenState(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        try
        {
            return JsonSerializer.Deserialize<RefreshTokenState>(value, s_jsonSerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ParsedRefreshToken? ParseRefreshToken(string? refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return null;

        var parts = refreshToken.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 4 || !string.Equals(parts[0], "rt1", StringComparison.Ordinal))
            return null;

        return new ParsedRefreshToken(parts[1], parts[2], parts[3]);
    }

    private static string BuildTokenName(string sessionId)
        => $"{RefreshTokenNamePrefix}{sessionId}";

    private static string ComposeRefreshToken(string userId, string sessionId, string secret)
        => $"rt1.{userId}.{sessionId}.{secret}";

    private static string CreateSecret()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string ComputeHash(string secret)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(bytes);
    }

    private static bool SecretsMatch(string secret, string expectedHash)
    {
        var computedBytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(secret));
        byte[] expectedBytes;

        try
        {
            expectedBytes = Convert.FromHexString(expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }

        return expectedBytes.Length == computedBytes.Length
            && CryptographicOperations.FixedTimeEquals(computedBytes, expectedBytes);
    }

    private sealed record RefreshTokenState(
        string token_hash,
        string security_stamp,
        DateTimeOffset created_at,
        DateTimeOffset expires_at);

    private sealed record ParsedRefreshToken(
        string user_id,
        string session_id,
        string secret);
}
