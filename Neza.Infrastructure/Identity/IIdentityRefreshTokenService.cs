using Neza.Entity.Users;

namespace Neza.Infrastructure.Identity;

public interface IIdentityRefreshTokenService
{
    Task<IdentityRefreshTokenGrant> IssueAsync(User user, CancellationToken cancellationToken);
    Task<IdentityRefreshTokenGrant?> RotateAsync(string refresh_token, CancellationToken cancellationToken);
    Task RevokeAsync(string? refresh_token, CancellationToken cancellationToken);
}
