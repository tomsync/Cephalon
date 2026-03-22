using Neza.Entity.Users;

namespace Neza.Infrastructure.Users;

public interface IUserWriteRepository
{
    Task<bool> ExistsByEmailAsync(string email, CancellationToken ct);
    Task AddAsync(User user, CancellationToken ct);
}
