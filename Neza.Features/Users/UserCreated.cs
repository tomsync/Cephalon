using Cephalon.Core.Interfaces;

namespace Neza.Features.Users;

public sealed record UserCreated(
    long id,
    string email,
    string display_name,
    DateTimeOffset created_at) : IOutboxMessage;
