using Neza.Entity.Users;

namespace Neza.Infrastructure.Users;

public interface IUserProfileWriteRepository
{
    Task AddAsync(UserProfile profile, CancellationToken ct);
}
