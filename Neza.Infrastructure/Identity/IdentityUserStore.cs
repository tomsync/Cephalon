using Cephalon.Core.Infrastructures;
using Cephalon.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Snowfake.ix;
using System.Security.Claims;

namespace Neza.Infrastructure.Identity;

public sealed class IdentityUserStore :
    IQueryableUserStore<User>,
    IUserPasswordStore<User>,
    IUserEmailStore<User>,
    IUserPhoneNumberStore<User>,
    IUserTwoFactorStore<User>,
    IUserLockoutStore<User>,
    IUserRoleStore<User>,
    IUserClaimStore<User>,
    IUserLoginStore<User>,
    IUserSecurityStampStore<User>,
    IUserAuthenticationTokenStore<User>,
    IUserAuthenticatorKeyStore<User>,
    IUserTwoFactorRecoveryCodeStore<User>
{
    private readonly WriteDbContext _dbContext;
    private readonly IdentityErrorDescriber _errorDescriber;
    private bool _disposed;

    public IdentityUserStore(WriteDbContext dbContext, IdentityErrorDescriber errorDescriber)
    {
        _dbContext = dbContext;
        _errorDescriber = errorDescriber;
    }

    public IQueryable<User> Users
    {
        get
        {
            ThrowIfDisposed();
            return _dbContext.Set<User>();
        }
    }

    public void Dispose()
    {
        _disposed = true;
    }

    public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.id.ToString());

    public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult<string?>(user.user_name);

    public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken)
    {
        user.user_name = userName ?? string.Empty;
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult<string?>(user.normalized_user_name);

    public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken)
    {
        user.normalized_user_name = normalizedName ?? string.Empty;
        return Task.CompletedTask;
    }

    public async Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        EnsureStamps(user);
        _dbContext.Set<User>().Add(user);
        return await SaveChangesAsync(cancellationToken);
    }

    public async Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        user.concurrency_stamp = GuidGenerator.NewString("N");
        _dbContext.Set<User>().Update(user);
        return await SaveChangesAsync(cancellationToken, useConcurrencyFailure: true);
    }

    public async Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        _dbContext.Set<User>().Remove(user);
        return await SaveChangesAsync(cancellationToken, useConcurrencyFailure: true);
    }

    public async Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (!SfidParser.TryParse<Sfid>(userId, out var parsedId))
            return null;

        return await _dbContext.Set<User>().FirstOrDefaultAsync(x => x.id == parsedId, cancellationToken);
    }

    public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        return _dbContext.Set<User>().FirstOrDefaultAsync(x => x.normalized_user_name == normalizedUserName, cancellationToken);
    }

    public Task SetPasswordHashAsync(User user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.password_hash = passwordHash;
        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.password_hash);

    public Task<bool> HasPasswordAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(!string.IsNullOrWhiteSpace(user.password_hash));

    public Task SetEmailAsync(User user, string? email, CancellationToken cancellationToken)
    {
        user.email = email ?? string.Empty;
        return Task.CompletedTask;
    }

    public Task<string?> GetEmailAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult<string?>(user.email);

    public Task<bool> GetEmailConfirmedAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.email_confirmed);

    public Task SetEmailConfirmedAsync(User user, bool confirmed, CancellationToken cancellationToken)
    {
        user.email_confirmed = confirmed;
        return Task.CompletedTask;
    }

    public Task<User?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        return _dbContext.Set<User>().FirstOrDefaultAsync(x => x.normalized_email == normalizedEmail, cancellationToken);
    }

    public Task<string?> GetNormalizedEmailAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult<string?>(user.normalized_email);

    public Task SetNormalizedEmailAsync(User user, string? normalizedEmail, CancellationToken cancellationToken)
    {
        user.normalized_email = normalizedEmail ?? string.Empty;
        return Task.CompletedTask;
    }

    public Task SetPhoneNumberAsync(User user, string? phoneNumber, CancellationToken cancellationToken)
    {
        user.phone_number = phoneNumber;
        return Task.CompletedTask;
    }

    public Task<string?> GetPhoneNumberAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.phone_number);

    public Task<bool> GetPhoneNumberConfirmedAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.phone_number_confirmed);

    public Task SetPhoneNumberConfirmedAsync(User user, bool confirmed, CancellationToken cancellationToken)
    {
        user.phone_number_confirmed = confirmed;
        return Task.CompletedTask;
    }

    public Task SetTwoFactorEnabledAsync(User user, bool enabled, CancellationToken cancellationToken)
    {
        user.two_factor_enabled = enabled;
        return Task.CompletedTask;
    }

    public Task<bool> GetTwoFactorEnabledAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.two_factor_enabled);

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.lockout_end);

    public Task SetLockoutEndDateAsync(User user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken)
    {
        user.lockout_end = lockoutEnd;
        return Task.CompletedTask;
    }

    public Task<int> IncrementAccessFailedCountAsync(User user, CancellationToken cancellationToken)
    {
        user.access_failed_count++;
        return Task.FromResult(user.access_failed_count);
    }

    public Task ResetAccessFailedCountAsync(User user, CancellationToken cancellationToken)
    {
        user.access_failed_count = 0;
        return Task.CompletedTask;
    }

    public Task<int> GetAccessFailedCountAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.access_failed_count);

    public Task<bool> GetLockoutEnabledAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult(user.lockout_enabled);

    public Task SetLockoutEnabledAsync(User user, bool enabled, CancellationToken cancellationToken)
    {
        user.lockout_enabled = enabled;
        return Task.CompletedTask;
    }

    public async Task AddToRoleAsync(User user, string roleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var role = await FindRoleByNormalizedNameAsync(roleName, cancellationToken)
            ?? throw new InvalidOperationException($"Role '{roleName}' does not exist.");

        var existing = await _dbContext.Set<UserRole>()
            .AnyAsync(x => x.user_id == user.id && x.role_id == role.id, cancellationToken);
        if (existing)
            return;

        _dbContext.Set<UserRole>().Add(new UserRole
        {
            user_id = user.id,
            role_id = role.id
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveFromRoleAsync(User user, string roleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var role = await FindRoleByNormalizedNameAsync(roleName, cancellationToken);
        if (role is null)
            return;

        var entry = await _dbContext.Set<UserRole>()
            .FirstOrDefaultAsync(x => x.user_id == user.id && x.role_id == role.id, cancellationToken);
        if (entry is null)
            return;

        _dbContext.Set<UserRole>().Remove(entry);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IList<string>> GetRolesAsync(User user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return await (
            from userRole in _dbContext.Set<UserRole>()
            join role in _dbContext.Set<Role>() on userRole.role_id equals role.id
            where userRole.user_id == user.id
            select role.name)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsInRoleAsync(User user, string roleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return await (
            from userRole in _dbContext.Set<UserRole>()
            join role in _dbContext.Set<Role>() on userRole.role_id equals role.id
            where userRole.user_id == user.id && role.normalized_name == roleName
            select userRole)
            .AnyAsync(cancellationToken);
    }

    public async Task<IList<User>> GetUsersInRoleAsync(string roleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return await (
            from userRole in _dbContext.Set<UserRole>()
            join role in _dbContext.Set<Role>() on userRole.role_id equals role.id
            join user in _dbContext.Set<User>() on userRole.user_id equals user.id
            where role.normalized_name == roleName
            select user)
            .ToListAsync(cancellationToken);
    }

    public async Task<IList<Claim>> GetClaimsAsync(User user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return await _dbContext.Set<UserClaim>()
            .Where(x => x.user_id == user.id)
            .Select(x => new Claim(x.claim_type, x.claim_value ?? string.Empty))
            .ToListAsync(cancellationToken);
    }

    public async Task AddClaimsAsync(User user, IEnumerable<Claim> claims, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        _dbContext.Set<UserClaim>().AddRange(claims.Select(claim => new UserClaim
        {
            user_id = user.id,
            claim_type = claim.Type,
            claim_value = claim.Value
        }));

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ReplaceClaimAsync(User user, Claim claim, Claim newClaim, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var entries = await _dbContext.Set<UserClaim>()
            .Where(x => x.user_id == user.id && x.claim_type == claim.Type && x.claim_value == claim.Value)
            .ToListAsync(cancellationToken);

        foreach (var entry in entries)
        {
            entry.claim_type = newClaim.Type;
            entry.claim_value = newClaim.Value;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveClaimsAsync(User user, IEnumerable<Claim> claims, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        foreach (var claim in claims)
        {
            var entries = await _dbContext.Set<UserClaim>()
                .Where(x => x.user_id == user.id && x.claim_type == claim.Type && x.claim_value == claim.Value)
                .ToListAsync(cancellationToken);

            _dbContext.Set<UserClaim>().RemoveRange(entries);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IList<User>> GetUsersForClaimAsync(Claim claim, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return await (
            from userClaim in _dbContext.Set<UserClaim>()
            join user in _dbContext.Set<User>() on userClaim.user_id equals user.id
            where userClaim.claim_type == claim.Type && userClaim.claim_value == claim.Value
            select user)
            .ToListAsync(cancellationToken);
    }

    public async Task AddLoginAsync(User user, UserLoginInfo login, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        _dbContext.Set<UserLogin>().Add(new UserLogin
        {
            login_provider = login.LoginProvider,
            provider_key = login.ProviderKey,
            provider_display_name = login.ProviderDisplayName,
            user_id = user.id
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveLoginAsync(User user, string loginProvider, string providerKey, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var entry = await _dbContext.Set<UserLogin>()
            .FirstOrDefaultAsync(
                x => x.user_id == user.id && x.login_provider == loginProvider && x.provider_key == providerKey,
                cancellationToken);
        if (entry is null)
            return;

        _dbContext.Set<UserLogin>().Remove(entry);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IList<UserLoginInfo>> GetLoginsAsync(User user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return await _dbContext.Set<UserLogin>()
            .Where(x => x.user_id == user.id)
            .Select(x => new UserLoginInfo(x.login_provider, x.provider_key, x.provider_display_name))
            .ToListAsync(cancellationToken);
    }

    public async Task<User?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return await (
            from login in _dbContext.Set<UserLogin>()
            join user in _dbContext.Set<User>() on login.user_id equals user.id
            where login.login_provider == loginProvider && login.provider_key == providerKey
            select user)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task SetSecurityStampAsync(User user, string stamp, CancellationToken cancellationToken)
    {
        user.security_stamp = stamp;
        return Task.CompletedTask;
    }

    public Task<string?> GetSecurityStampAsync(User user, CancellationToken cancellationToken)
        => Task.FromResult<string?>(user.security_stamp);

    public async Task SetTokenAsync(User user, string loginProvider, string name, string? value, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var entry = await FindTokenEntryAsync(user.id, loginProvider, name, cancellationToken);
        if (entry is null)
        {
            _dbContext.Set<UserToken>().Add(new UserToken
            {
                user_id = user.id,
                login_provider = loginProvider,
                name = name,
                value = value
            });
        }
        else
        {
            entry.value = value;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveTokenAsync(User user, string loginProvider, string name, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var entry = await FindTokenEntryAsync(user.id, loginProvider, name, cancellationToken);
        if (entry is null)
            return;

        _dbContext.Set<UserToken>().Remove(entry);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<string?> GetTokenAsync(User user, string loginProvider, string name, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return (await FindTokenEntryAsync(user.id, loginProvider, name, cancellationToken))?.value;
    }

    public Task SetAuthenticatorKeyAsync(User user, string key, CancellationToken cancellationToken)
        => SetTokenAsync(
            user,
            IdentityRecoveryCodeStoreConstants.InternalLoginProvider,
            IdentityRecoveryCodeStoreConstants.AuthenticatorKeyTokenName,
            key,
            cancellationToken);

    public Task<string?> GetAuthenticatorKeyAsync(User user, CancellationToken cancellationToken)
        => GetTokenAsync(
            user,
            IdentityRecoveryCodeStoreConstants.InternalLoginProvider,
            IdentityRecoveryCodeStoreConstants.AuthenticatorKeyTokenName,
            cancellationToken);

    public Task ReplaceCodesAsync(User user, IEnumerable<string> recoveryCodes, CancellationToken cancellationToken)
        => SetTokenAsync(
            user,
            IdentityRecoveryCodeStoreConstants.InternalLoginProvider,
            IdentityRecoveryCodeStoreConstants.RecoveryCodesTokenName,
            string.Join(';', recoveryCodes),
            cancellationToken);

    public async Task<bool> RedeemCodeAsync(User user, string code, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var value = await GetTokenAsync(
            user,
            IdentityRecoveryCodeStoreConstants.InternalLoginProvider,
            IdentityRecoveryCodeStoreConstants.RecoveryCodesTokenName,
            cancellationToken);

        var codes = SplitRecoveryCodes(value);
        if (!codes.Remove(code))
            return false;

        await ReplaceCodesAsync(user, codes, cancellationToken);
        return true;
    }

    public async Task<int> CountCodesAsync(User user, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var value = await GetTokenAsync(
            user,
            IdentityRecoveryCodeStoreConstants.InternalLoginProvider,
            IdentityRecoveryCodeStoreConstants.RecoveryCodesTokenName,
            cancellationToken);

        return SplitRecoveryCodes(value).Count;
    }

    private async Task<Role?> FindRoleByNormalizedNameAsync(string normalizedRoleName, CancellationToken cancellationToken)
        => await _dbContext.Set<Role>().FirstOrDefaultAsync(x => x.normalized_name == normalizedRoleName, cancellationToken);

    private async Task<UserToken?> FindTokenEntryAsync(Sfid userId, string loginProvider, string name, CancellationToken cancellationToken)
        => await _dbContext.Set<UserToken>()
            .FirstOrDefaultAsync(
                x => x.user_id == userId && x.login_provider == loginProvider && x.name == name,
                cancellationToken);

    private static HashSet<string> SplitRecoveryCodes(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.Ordinal);
    }

    private async Task<IdentityResult> SaveChangesAsync(CancellationToken cancellationToken, bool useConcurrencyFailure = false)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return IdentityResult.Success;
        }
        catch (DbUpdateConcurrencyException) when (useConcurrencyFailure)
        {
            return IdentityResult.Failed(_errorDescriber.ConcurrencyFailure());
        }
        catch (DbUpdateException ex)
        {
            return IdentityResult.Failed(new IdentityError
            {
                Code = "DatabaseFailure",
                Description = ex.InnerException?.Message ?? ex.Message
            });
        }
    }

    private static void EnsureStamps(User user)
    {
        if (string.IsNullOrWhiteSpace(user.security_stamp))
            user.security_stamp = GuidGenerator.NewString("N");

        if (string.IsNullOrWhiteSpace(user.concurrency_stamp))
            user.concurrency_stamp = GuidGenerator.NewString("N");
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(IdentityUserStore));
    }
}
