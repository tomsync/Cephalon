using Cephalon.Core.Infrastructures;
using Cephalon.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Identity;
using Snowfake.ix;
using System.Security.Claims;

namespace Neza.Infrastructure.Identity;

public sealed class IdentityRoleStore :
    IQueryableRoleStore<Role>,
    IRoleClaimStore<Role>
{
    private readonly WriteDbContext _dbContext;
    private readonly IdentityErrorDescriber _errorDescriber;
    private bool _disposed;

    public IdentityRoleStore(WriteDbContext dbContext, IdentityErrorDescriber errorDescriber)
    {
        _dbContext = dbContext;
        _errorDescriber = errorDescriber;
    }

    public IQueryable<Role> Roles
    {
        get
        {
            ThrowIfDisposed();
            return _dbContext.Set<Role>();
        }
    }

    public void Dispose()
    {
        _disposed = true;
    }

    public async Task<IdentityResult> CreateAsync(Role role, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        _dbContext.Set<Role>().Add(role);
        return await SaveChangesAsync(cancellationToken);
    }

    public async Task<IdentityResult> UpdateAsync(Role role, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        role.concurrency_stamp = GuidGenerator.NewString("N");
        _dbContext.Set<Role>().Update(role);
        return await SaveChangesAsync(cancellationToken, useConcurrencyFailure: true);
    }

    public async Task<IdentityResult> DeleteAsync(Role role, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        _dbContext.Set<Role>().Remove(role);
        return await SaveChangesAsync(cancellationToken, useConcurrencyFailure: true);
    }

    public Task<string> GetRoleIdAsync(Role role, CancellationToken cancellationToken)
        => Task.FromResult(role.id.ToString());

    public Task<string?> GetRoleNameAsync(Role role, CancellationToken cancellationToken)
        => Task.FromResult<string?>(role.name);

    public Task SetRoleNameAsync(Role role, string? roleName, CancellationToken cancellationToken)
    {
        role.name = roleName ?? string.Empty;
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedRoleNameAsync(Role role, CancellationToken cancellationToken)
        => Task.FromResult<string?>(role.normalized_name);

    public Task SetNormalizedRoleNameAsync(Role role, string? normalizedName, CancellationToken cancellationToken)
    {
        role.normalized_name = normalizedName ?? string.Empty;
        return Task.CompletedTask;
    }

    public async Task<Role?> FindByIdAsync(string roleId, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (!SfidParser.TryParse<Sfid>(roleId, out var parsedId))
            return null;

        return await _dbContext.Set<Role>().FirstOrDefaultAsync(x => x.id == parsedId, cancellationToken);
    }

    public Task<Role?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        return _dbContext.Set<Role>().FirstOrDefaultAsync(x => x.normalized_name == normalizedRoleName, cancellationToken);
    }

    public async Task<IList<Claim>> GetClaimsAsync(Role role, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return await _dbContext.Set<RoleClaim>()
            .Where(x => x.role_id == role.id)
            .Select(x => new Claim(x.claim_type, x.claim_value ?? string.Empty))
            .ToListAsync(cancellationToken);
    }

    public async Task AddClaimAsync(Role role, Claim claim, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        _dbContext.Set<RoleClaim>().Add(new RoleClaim
        {
            role_id = role.id,
            claim_type = claim.Type,
            claim_value = claim.Value
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveClaimAsync(Role role, Claim claim, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        var entries = await _dbContext.Set<RoleClaim>()
            .Where(x => x.role_id == role.id && x.claim_type == claim.Type && x.claim_value == claim.Value)
            .ToListAsync(cancellationToken);

        _dbContext.Set<RoleClaim>().RemoveRange(entries);
        await _dbContext.SaveChangesAsync(cancellationToken);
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

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, nameof(IdentityRoleStore));
    }
}
