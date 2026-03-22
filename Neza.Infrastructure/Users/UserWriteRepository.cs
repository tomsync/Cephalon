using Cephalon.Core.Infrastructures;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Users;

namespace Neza.Infrastructure.Users;

public sealed class UserWriteRepository : IUserWriteRepository
{
    private readonly WriteDbContext _dbContext;

    public UserWriteRepository(WriteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct)
    {
        var normalizedEmail = User.NormalizeKey(email);
        return _dbContext.Set<User>().AnyAsync(user => user.normalized_email == normalizedEmail, ct);
    }

    public Task AddAsync(User user, CancellationToken ct)
    {
        _dbContext.Set<User>().Add(user);
        return Task.CompletedTask;
    }
}
