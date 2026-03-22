namespace Neza.Contracts.Users;

public sealed record CreateUserRequest(
    string email,
    string display_name,
    string? bio);
