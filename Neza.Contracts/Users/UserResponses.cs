namespace Neza.Contracts.Users;

public sealed record UserResponse(
    long id,
    string email,
    string display_name,
    string? bio,
    DateTimeOffset created_at);
