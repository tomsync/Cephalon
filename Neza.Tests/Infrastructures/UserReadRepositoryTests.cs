using Cephalon.Extensions;
using Cephalon.Extensions.Models;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Users;
using Neza.Infrastructure.Persistence;
using Neza.Infrastructure.Users;
using Snowfake.ix;

namespace Neza.Tests.Infrastructures;

public class UserReadRepositoryTests
{
    [Fact]
    public async Task ListAsync_ShouldReturnUsersWithoutProfiles()
    {
        var options = new DbContextOptionsBuilder<NezaReadDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        await using (var dbContext = new NezaReadDbContext(options))
        {
            await dbContext.Database.EnsureCreatedAsync();

            var tenantId = Sfid.FromInt64(1);
            var userWithProfile = new User(Sfid.FromInt64(100), "with-profile@example.com", "With Profile")
            {
                tenant_id = tenantId
            };
            var userWithoutProfile = new User(Sfid.FromInt64(101), "without-profile@example.com", "Without Profile")
            {
                tenant_id = tenantId
            };
            var profile = new UserProfile(userWithProfile.id, "Has bio")
            {
                tenant_id = tenantId
            };

            dbContext.Set<User>().AddRange(userWithProfile, userWithoutProfile);
            dbContext.Set<UserProfile>().Add(profile);
            await dbContext.SaveChangesAsync();
        }

        await using (var dbContext = new NezaReadDbContext(options))
        {
            var repository = new UserReadRepository(dbContext);

            var items = await repository.ListAsync(new SieveModel(), CancellationToken.None);

            items.list.Should().HaveCount(2);
            items.list.Should().Contain(item => item.email == "with-profile@example.com" && item.bio == "Has bio");
            items.list.Should().Contain(item => item.email == "without-profile@example.com" && item.bio == null);
            items.total_items.Should().Be(2);
        }
    }

    [Fact]
    public async Task ListAsync_ShouldApplyPagingAndSearch()
    {
        var options = new DbContextOptionsBuilder<NezaReadDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        await using (var dbContext = new NezaReadDbContext(options))
        {
            await dbContext.Database.EnsureCreatedAsync();

            var tenantId = Sfid.FromInt64(1);
            var users = new[]
            {
                new User(Sfid.FromInt64(100), "alice@example.com", "Alice") { tenant_id = tenantId },
                new User(Sfid.FromInt64(101), "bravo@example.com", "Bravo") { tenant_id = tenantId },
                new User(Sfid.FromInt64(102), "charlie@example.com", "Charlie") { tenant_id = tenantId }
            };

            dbContext.Set<User>().AddRange(users);
            await dbContext.SaveChangesAsync();
        }

        await using (var dbContext = new NezaReadDbContext(options))
        {
            var repository = new UserReadRepository(dbContext);

            var page = await repository.ListAsync(
                new SieveModel
                {
                    page = 1,
                    page_size = 1,
                    search = "bravo",
                    sorts = "-created_at"
                },
                CancellationToken.None);

            page.total_items.Should().Be(1);
            page.list.Should().ContainSingle();
            page.list.Single().email.Should().Be("bravo@example.com");
            page.page_no.Should().Be(1);
            page.page_size.Should().Be(1);
        }
    }

    [Fact]
    public async Task ListAsync_ShouldSortByEmail_OnRelationalProvider()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<NezaReadDbContext>()
            .UseSqlite(connection)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        await using (var dbContext = new NezaReadDbContext(options))
        {
            await dbContext.Database.EnsureCreatedAsync();

            var tenantId = Sfid.FromInt64(1);
            var zebra = new User(Sfid.FromInt64(100), "zebra@example.com", "Zebra")
            {
                tenant_id = tenantId
            };
            var alpha = new User(Sfid.FromInt64(101), "alpha@example.com", "Alpha")
            {
                tenant_id = tenantId
            };
            var middle = new User(Sfid.FromInt64(102), "middle@example.com", "Middle")
            {
                tenant_id = tenantId
            };
            var profile = new UserProfile(alpha.id, "Has bio")
            {
                tenant_id = tenantId
            };

            dbContext.Set<User>().AddRange(zebra, alpha, middle);
            dbContext.Set<UserProfile>().Add(profile);
            await dbContext.SaveChangesAsync();
        }

        await using (var dbContext = new NezaReadDbContext(options))
        {
            var repository = new UserReadRepository(dbContext);

            var page = await repository.ListAsync(
                new SieveModel
                {
                    page = 1,
                    page_size = 10,
                    sorts = "email"
                },
                CancellationToken.None);

            page.total_items.Should().Be(3);
            page.list.Select(item => item.email).Should().ContainInOrder(
                "alpha@example.com",
                "middle@example.com",
                "zebra@example.com");
            page.list.Single(item => item.email == "alpha@example.com").bio.Should().Be("Has bio");
        }
    }

    [Fact]
    public async Task ListAsync_ShouldSearchNumericTermAcrossIdAndText_OnRelationalProvider()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<NezaReadDbContext>()
            .UseSqlite(connection)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        await using (var dbContext = new NezaReadDbContext(options))
        {
            await dbContext.Database.EnsureCreatedAsync();

            var tenantId = Sfid.FromInt64(1);
            var idMatch = new User(Sfid.FromInt64(77), "alpha@example.com", "Alpha")
            {
                tenant_id = tenantId
            };
            var emailMatch = new User(Sfid.FromInt64(101), "user77@example.com", "Bravo")
            {
                tenant_id = tenantId
            };
            var bioMatch = new User(Sfid.FromInt64(102), "charlie@example.com", "Charlie")
            {
                tenant_id = tenantId
            };
            var profile = new UserProfile(bioMatch.id, "Team 77")
            {
                tenant_id = tenantId
            };

            dbContext.Set<User>().AddRange(idMatch, emailMatch, bioMatch);
            dbContext.Set<UserProfile>().Add(profile);
            await dbContext.SaveChangesAsync();
        }

        await using (var dbContext = new NezaReadDbContext(options))
        {
            var repository = new UserReadRepository(dbContext);

            var page = await repository.ListAsync(
                new SieveModel
                {
                    page = 1,
                    page_size = 10,
                    search = "77"
                },
                CancellationToken.None);

            page.total_items.Should().Be(3);
            page.list.Select(item => item.id).Should().BeEquivalentTo([77L, 101L, 102L]);
        }
    }

    [Fact]
    public async Task ListAsync_ShouldSearchNumericTermWithinIdText_OnRelationalProvider()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<NezaReadDbContext>()
            .UseSqlite(connection)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        await using (var dbContext = new NezaReadDbContext(options))
        {
            await dbContext.Database.EnsureCreatedAsync();

            var tenantId = Sfid.FromInt64(1);
            var partialIdMatch = new User(Sfid.FromInt64(2035004069060415488), "alpha@example.com", "Alpha")
            {
                tenant_id = tenantId
            };
            var noMatch = new User(Sfid.FromInt64(101), "bravo@example.com", "Bravo")
            {
                tenant_id = tenantId
            };

            dbContext.Set<User>().AddRange(partialIdMatch, noMatch);
            await dbContext.SaveChangesAsync();
        }

        await using (var dbContext = new NezaReadDbContext(options))
        {
            var repository = new UserReadRepository(dbContext);

            var page = await repository.ListAsync(
                new SieveModel
                {
                    page = 1,
                    page_size = 10,
                    search = "88"
                },
                CancellationToken.None);

            page.total_items.Should().Be(1);
            page.list.Should().ContainSingle();
            page.list.Single().id.Should().Be(2035004069060415488);
        }
    }
}
