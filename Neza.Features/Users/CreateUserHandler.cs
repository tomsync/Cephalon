using Cephalon.Core.Interfaces;
using Neza.Entity.Users;
using Neza.Infrastructure.Users;
using Snowfake.ix;
using Snowfake.ix.Abstractions;

namespace Neza.Features.Users;

public sealed class CreateUserHandler
{
    public async Task<UserResponse> Handle(
        CreateUserCommand command,
        IUserWriteRepository users,
        IUserProfileWriteRepository profiles,
        IOutboxCollector outbox,
        ISfidGenerator snowfakeGenerator,
        CancellationToken ct)
    {
        var user = new User(snowfakeGenerator.Next<Sfid>(), command.email, command.display_name);
        var profile = new UserProfile(user.id, command.bio);

        await users.AddAsync(user, ct);
        await profiles.AddAsync(profile, ct);

        outbox.Enqueue(new UserCreated(user.id.Value, user.email, user.display_name, user.created_at));
        return UserMappings.ToResponse(user, profile);
    }
}
