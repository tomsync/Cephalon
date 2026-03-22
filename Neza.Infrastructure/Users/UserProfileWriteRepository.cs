using Cephalon.Core.Infrastructures;
using Neza.Entity.Users;

namespace Neza.Infrastructure.Users;

public sealed class UserProfileWriteRepository : IUserProfileWriteRepository
{
    private readonly WriteDbContext _dbContext;

    public UserProfileWriteRepository(WriteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task AddAsync(UserProfile profile, CancellationToken ct)
    {
        _dbContext.Set<UserProfile>().Add(profile);
        return Task.CompletedTask;
    }
}
