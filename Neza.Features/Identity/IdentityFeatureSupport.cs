using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Neza.Infrastructure.Identity;
using System.Security.Claims;
using System.Text;

namespace Neza.Features.Identity;

internal static class IdentityFeatureSupport
{
    public const string AdminRoleName = "admin";

    public static ResultModel<TResponse> Unauthorized<TResponse>(string message)
        => ResultModel.Fail<TResponse>(message, StatusCodes.Status401Unauthorized);

    public static ResultModel<TResponse> Forbidden<TResponse>(string message)
        => ResultModel.Fail<TResponse>(message, StatusCodes.Status403Forbidden);

    public static ResultModel<TResponse> NotFound<TResponse>(string message)
        => ResultModel.Fail<TResponse>(message, StatusCodes.Status404NotFound);

    public static ResultModel<TResponse> Conflict<TResponse>(string message)
        => ResultModel.Fail<TResponse>(message, StatusCodes.Status409Conflict);

    public static ResultModel<TResponse> FromIdentityResult<TResponse>(IdentityResult result, string fallbackMessage)
    {
        var errors = result.Errors
            .Select(error => new Error
            {
                key = error.Code,
                message = error.Description
            })
            .ToArray();

        var message = errors.FirstOrDefault()?.message ?? fallbackMessage;
        return ResultModel.Fail<TResponse>(message, StatusCodes.Status400BadRequest, errors);
    }

    public static async Task<User?> FindCurrentUserAsync(
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        if (!abacContext.IsAuthenticated || string.IsNullOrWhiteSpace(abacContext.UserId))
            return null;

        return await userManager.FindByIdAsync(abacContext.UserId);
    }

    public static async Task<IdentityUserResponse> BuildUserResponseAsync(
        User user,
        UserManager<User> userManager,
        WriteDbContext dbContext,
        CancellationToken ct)
        => await BuildUserResponseAsync(user, userManager, dbContext, roles: null, userClaims: null, ct);

    internal static async Task<IdentityUserResponse> BuildUserResponseAsync(
        User user,
        UserManager<User> userManager,
        WriteDbContext dbContext,
        IReadOnlyCollection<string>? roles,
        IReadOnlyCollection<Claim>? userClaims,
        CancellationToken ct)
    {
        var profile = dbContext.ChangeTracker
            .Entries<UserProfile>()
            .Where(entry => entry.State != EntityState.Deleted && entry.Entity.user_id == user.id)
            .Select(entry => entry.Entity)
            .FirstOrDefault();

        if (profile is null)
        {
            profile = await dbContext.Set<UserProfile>()
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.user_id == user.id, ct);
        }

        var resolvedRolesSource = roles ?? (IReadOnlyCollection<string>)(await userManager.GetRolesAsync(user)).ToArray();
        var resolvedRoles = resolvedRolesSource
            .Where(roleName => !string.IsNullOrWhiteSpace(roleName))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(roleName => roleName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var resolvedUserClaims = userClaims ?? (IReadOnlyCollection<Claim>)(await userManager.GetClaimsAsync(user)).ToArray();
        var claims = MapClaims(resolvedUserClaims);

        return new IdentityUserResponse(
            user.id.Value,
            user.platform_user_id?.Value,
            user.user_name,
            user.email,
            user.email_confirmed,
            user.phone_number,
            user.phone_number_confirmed,
            user.two_factor_enabled,
            user.lockout_enabled,
            user.lockout_end,
            user.access_failed_count,
            user.display_name,
            profile?.bio,
            resolvedRoles,
            claims,
            user.created_at);
    }

    public static IdentityMembershipResponse MapMembershipResponse(TenantMembershipSnapshot membership)
        => new(
            membership.membership_id.Value,
            membership.tenant_id.Value,
            membership.tenant_slug,
            membership.tenant_display_name,
            membership.platform_user_id.Value,
            membership.primary_email,
            membership.user_name,
            membership.display_name,
            membership.phone_number,
            membership.tenant_user_id,
            membership.status.ToString(),
            membership.is_owner,
            membership.is_default_tenant,
            membership.role_names);

    public static async Task<IdentityRoleResponse> BuildRoleResponseAsync(Role role, RoleManager<Role> roleManager)
    {
        var claims = MapClaims(await roleManager.GetClaimsAsync(role));
        return new IdentityRoleResponse(role.id.Value, role.name, claims);
    }

    public static async Task<IdentitySessionResponse> BuildSessionResponseAsync(
        User user,
        UserManager<User> userManager,
        IIdentityAccessTokenFactory tokenFactory,
        IdentityRefreshTokenGrant refreshTokenGrant,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var userClaims = (await userManager.GetClaimsAsync(user)).ToArray();
        List<Claim> claims = [.. userClaims];

        var roleData = await (
            from userRole in dbContext.Set<UserRole>().AsNoTracking()
            join role in dbContext.Set<Role>().AsNoTracking() on userRole.role_id equals role.id
            join roleClaim in dbContext.Set<RoleClaim>().AsNoTracking() on role.id equals roleClaim.role_id into roleClaims
            from roleClaim in roleClaims.DefaultIfEmpty()
            where userRole.user_id == user.id
            select new
            {
                role_name = role.name,
                claim_type = roleClaim != null ? roleClaim.claim_type : null,
                claim_value = roleClaim != null ? roleClaim.claim_value : null
            })
            .ToListAsync(ct);

        var roles = roleData
            .Select(x => x.role_name)
            .Where(roleName => !string.IsNullOrWhiteSpace(roleName))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(roleName => roleName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        claims.AddRange(roleData
            .Where(x => !string.IsNullOrWhiteSpace(x.claim_type))
            .Select(x => new Claim(x.claim_type!, x.claim_value ?? string.Empty)));

        var deduplicatedClaims = claims
            .GroupBy(claim => $"{claim.Type}\u001F{claim.Value}", StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();

        var token = tokenFactory.Create(user, roles, deduplicatedClaims);
        var userResponse = await BuildUserResponseAsync(user, userManager, dbContext, roles, userClaims, ct);

        return new IdentitySessionResponse(
            userResponse,
            token.access_token,
            token.token_type,
            token.expires_at,
            refreshTokenGrant.refresh_token,
            refreshTokenGrant.refresh_expires_at,
            requires_two_factor: false);
    }

    public static IReadOnlyList<IdentityClaimResponse> MapClaims(IEnumerable<Claim> claims)
        => claims
            .Where(claim => !string.IsNullOrWhiteSpace(claim.Type))
            .GroupBy(claim => $"{claim.Type}\u001F{claim.Value}", StringComparer.Ordinal)
            .Select(group =>
            {
                var claim = group.First();
                return new IdentityClaimResponse(claim.Type, claim.Value);
            })
            .OrderBy(claim => claim.claim_type, StringComparer.Ordinal)
            .ThenBy(claim => claim.claim_value, StringComparer.Ordinal)
            .ToArray();

    public static IReadOnlyList<IdentityExternalLoginResponse> MapLogins(IEnumerable<UserLoginInfo> logins)
        => logins
            .Select(login => new IdentityExternalLoginResponse(
                login.LoginProvider,
                login.ProviderKey,
                login.ProviderDisplayName))
            .OrderBy(login => login.login_provider, StringComparer.Ordinal)
            .ThenBy(login => login.provider_key, StringComparer.Ordinal)
            .ToArray();

    public static string NormalizeCode(string? code)
        => string.IsNullOrWhiteSpace(code)
            ? string.Empty
            : code.Replace(" ", string.Empty, StringComparison.Ordinal)
                .Replace("-", string.Empty, StringComparison.Ordinal);

    public static string FormatAuthenticatorKey(string unformattedKey)
    {
        var formatted = new StringBuilder();

        for (var index = 0; index < unformattedKey.Length; index += 4)
        {
            if (formatted.Length > 0)
                formatted.Append(' ');

            var take = Math.Min(4, unformattedKey.Length - index);
            formatted.Append(unformattedKey.AsSpan(index, take).ToString().ToLowerInvariant());
        }

        return formatted.ToString();
    }

    public static string BuildAuthenticatorUri(string issuer, User user, string key)
    {
        var label = Uri.EscapeDataString($"{issuer}:{user.email}");
        var encodedIssuer = Uri.EscapeDataString(issuer);
        var encodedKey = Uri.EscapeDataString(key);
        return $"otpauth://totp/{label}?secret={encodedKey}&issuer={encodedIssuer}&digits=6";
    }
}
