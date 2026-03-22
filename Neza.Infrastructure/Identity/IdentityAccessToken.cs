namespace Neza.Infrastructure.Identity;

public sealed record IdentityAccessToken(
    string access_token,
    string token_type,
    DateTimeOffset expires_at);
