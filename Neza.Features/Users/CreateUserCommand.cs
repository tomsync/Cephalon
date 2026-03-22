using Cephalon.Extensions.Behaviors;

namespace Neza.Features.Users;

[Transactional(UseOutbox = true)]
public sealed record CreateUserCommand(
    string email,
    string display_name,
    string? bio);
