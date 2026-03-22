using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Users;
using Neza.Infrastructure.Persistence;
using Neza.Infrastructure.Users;
using Snowfake.ix;

namespace Neza.Benchmark;

internal static class UserReadRepositoryBenchmarkDatabase
{
    public static (SqliteConnection connection, DbContextOptions<NezaReadDbContext> dbOptions, Sfid[] sampleIds) Create(int userCount, int sampleCount)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var dbOptions = new DbContextOptionsBuilder<NezaReadDbContext>()
            .UseSqlite(connection)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        var sampleIds = new Sfid[sampleCount];
        var tenantId = Sfid.FromInt64(1);

        using var dbContext = new NezaReadDbContext(dbOptions);
        dbContext.Database.EnsureCreated();

        var users = new List<User>(userCount);
        var profiles = new List<UserProfile>(userCount);

        for (var i = 0; i < userCount; i++)
        {
            var userId = Sfid.FromInt64(i + 1);
            var user = new User(userId, $"user{i}@example.com", $"User {i}")
            {
                tenant_id = tenantId
            };
            var profile = new UserProfile(user.id, $"Bio {i}");
            profile.tenant_id = tenantId;
            users.Add(user);
            profiles.Add(profile);

            if (i < sampleCount)
                sampleIds[i] = user.id;
        }

        dbContext.Set<User>().AddRange(users);
        dbContext.Set<UserProfile>().AddRange(profiles);
        dbContext.SaveChanges();

        return (connection, dbOptions, sampleIds);
    }
}

internal sealed class LegacyUserReadRepository
{
    private readonly NezaReadDbContext _dbContext;

    public LegacyUserReadRepository(NezaReadDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<UserReadModel?> FindAsync(Sfid id, CancellationToken ct)
    {
        return (
            from user in _dbContext.Set<User>().AsNoTracking()
            join profile in _dbContext.Set<UserProfile>().AsNoTracking()
                on user.id equals profile.user_id into profiles
            from profile in profiles.DefaultIfEmpty()
            where user.id == id
            select new UserReadModel(
                user.id,
                user.email,
                user.display_name,
                profile != null ? profile.bio : null,
                user.created_at))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<UserReadModel>> ListAsync(CancellationToken ct)
    {
        return await (
            from user in _dbContext.Set<User>().AsNoTracking()
            join profile in _dbContext.Set<UserProfile>().AsNoTracking()
                on user.id equals profile.user_id into profiles
            from profile in profiles.DefaultIfEmpty()
            orderby user.created_at descending
            select new UserReadModel(
                user.id,
                user.email,
                user.display_name,
                profile != null ? profile.bio : null,
                user.created_at))
            .ToListAsync(ct);
    }
}
