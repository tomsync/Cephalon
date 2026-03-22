using Cephalon.Core.Extensions;
using Cephalon.Core.Infrastructures;
using Cephalon.Extensions;
using Cephalon.Extensions.Models;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Users;
using Snowfake.ix;
using System.Globalization;

namespace Neza.Infrastructure.Users;

public sealed class UserReadRepository : IUserReadRepository
{
    private static readonly Func<ReadDbContext, Sfid, IAsyncEnumerable<UserReadModel>> _findByIdQuery = EF.CompileAsyncQuery(
        (ReadDbContext dbContext, Sfid id) =>
            dbContext.Set<User>()
                .AsNoTracking()
                .Where(user => user.id == id)
                .Select(user => new UserReadModel(
                    user.id.Value,
                    user.email,
                    user.display_name,
                    dbContext.Set<UserProfile>()
                        .AsNoTracking()
                        .Where(profile => profile.user_id == user.id)
                        .Select(profile => profile.bio)
                        .FirstOrDefault(),
                    user.created_at)));

    private readonly ReadDbContext _dbContext;

    public UserReadRepository(ReadDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<UserReadModel?> FindAsync(Sfid id, CancellationToken ct)
    {
        await foreach (var item in _findByIdQuery(_dbContext, id).WithCancellation(ct))
        {
            return item;
        }

        return null;
    }

    public async Task<PaginatedResult<UserReadModel>> ListAsync(SieveModel sieve, CancellationToken ct)
    {
        var normalized = (sieve ?? new SieveModel()).Normalize();

        var query =
            from user in _dbContext.Set<User>().AsNoTracking()
            join profile in _dbContext.Set<UserProfile>().AsNoTracking()
                on user.id equals profile.user_id into profileGroup
            from profile in profileGroup.DefaultIfEmpty()
            select new UserReadProjection
            {
                id_key = user.id,
                id = user.id.Value,
                email = user.email,
                display_name = user.display_name,
                bio = profile == null ? null : profile.bio,
                created_at = user.created_at
            };

        query = query.ApplyFilters(normalized.filters);
        query = ApplySearch(query, normalized.search);
        query = query.ApplySorting(normalized.sorts);

        var page = await query.ToPagedAsync(
            new SieveModel
            {
                page = normalized.page,
                page_size = normalized.page_size
            },
            ct);

        return new PaginatedResult<UserReadModel>(
            page.list
                .Select(item => new UserReadModel(
                    item.id,
                    item.email,
                    item.display_name,
                    item.bio,
                    item.created_at))
                .ToArray(),
            page.total_items,
            page.page_no,
            page.page_size);
    }

    private IQueryable<UserReadProjection> ApplySearch(IQueryable<UserReadProjection> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        foreach (var term in search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            IQueryable<Sfid> matchingIds = query
                .ApplySearch(term)
                .Select(item => item.id_key);

            if (long.TryParse(term, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            {
                var partialIdMatches = BuildPartialIdMatchesQuery(term);
                matchingIds = matchingIds.Union(partialIdMatches);
            }

            query = query.Where(item => matchingIds.Contains(item.id_key));
        }

        return query;
    }

    private IQueryable<Sfid> BuildPartialIdMatchesQuery(string term)
    {
        var pattern = $"%{term}%";
        var users = _dbContext.Set<User>();
        var providerName = _dbContext.Database.ProviderName ?? string.Empty;

        if (providerName.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ||
            providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return users
                .FromSqlInterpolated($"SELECT * FROM users WHERE CAST(id AS TEXT) LIKE {pattern}")
                .AsNoTracking()
                .Select(user => user.id);
        }

        if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            return users
                .FromSqlInterpolated($"SELECT * FROM users WHERE CONVERT(varchar(32), id) LIKE {pattern}")
                .AsNoTracking()
                .Select(user => user.id);
        }

        if (providerName.Contains("MySql", StringComparison.OrdinalIgnoreCase))
        {
            return users
                .FromSqlInterpolated($"SELECT * FROM users WHERE CAST(id AS CHAR) LIKE {pattern}")
                .AsNoTracking()
                .Select(user => user.id);
        }

        if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
        {
            return users
                .FromSqlInterpolated($"SELECT * FROM users WHERE TO_CHAR(id) LIKE {pattern}")
                .AsNoTracking()
                .Select(user => user.id);
        }

        return users
            .AsNoTracking()
            .AsEnumerable()
            .Where(user => user.id.Value.ToString().Contains(term, StringComparison.Ordinal))
            .Select(user => user.id)
            .AsQueryable();
    }
}

sealed class UserReadProjection
{
    public Sfid id_key { get; init; }

    [Sieve(CanFilter = true, CanSort = true)]
    public long id { get; init; }

    [Sieve(CanFilter = true, CanSort = true, CanSearch = true)]
    public string email { get; init; } = string.Empty;

    [Sieve(CanFilter = true, CanSort = true, CanSearch = true)]
    public string display_name { get; init; } = string.Empty;

    [Sieve(CanFilter = true, CanSort = true, CanSearch = true)]
    public string? bio { get; init; }

    [Sieve(CanFilter = true, CanSort = true)]
    public DateTimeOffset created_at { get; init; }
}
