using Neza.Entity.Users;

namespace Neza.Infrastructure.Identity;

public sealed record IdentityRefreshTokenGrant(
    User user,
    string refresh_token,
    DateTimeOffset refresh_expires_at);
