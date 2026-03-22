using Cephalon.Core.Infrastructures;
using Cephalon.Core.Models.Settings;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Neza.Entity.Users;
using Neza.Infrastructure.Identity;
using Snowfake.ix;

namespace Neza.Tests.Identity;

public sealed class IdentityRefreshTokenServiceTests
{
    [Fact]
    public async Task IssueAsync_should_create_refresh_token_for_user()
    {
        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);
        var user = CreateUser(100, 200);

        dbContext.Set<User>().Add(user);
        await dbContext.SaveChangesAsync();

        var grant = await service.IssueAsync(user, CancellationToken.None);

        grant.refresh_token.Should().StartWith("rt1.");
        grant.refresh_expires_at.Should().BeAfter(DateTimeOffset.UtcNow);
        dbContext.Set<Neza.Entity.Identity.UserToken>().Should().ContainSingle();
    }

    [Fact]
    public async Task RotateAsync_should_rotate_secret_and_invalidate_previous_refresh_token()
    {
        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);
        var user = CreateUser(101, 201);

        dbContext.Set<User>().Add(user);
        await dbContext.SaveChangesAsync();

        var issuedGrant = await service.IssueAsync(user, CancellationToken.None);

        var rotatedGrant = await service.RotateAsync(issuedGrant.refresh_token, CancellationToken.None);
        var secondRotation = await service.RotateAsync(issuedGrant.refresh_token, CancellationToken.None);

        rotatedGrant.Should().NotBeNull();
        rotatedGrant!.refresh_token.Should().NotBe(issuedGrant.refresh_token);
        secondRotation.Should().BeNull();
    }

    [Fact]
    public async Task RevokeAsync_should_remove_matching_refresh_token()
    {
        await using var dbContext = CreateDbContext();
        var service = CreateService(dbContext);
        var user = CreateUser(102, 202);

        dbContext.Set<User>().Add(user);
        await dbContext.SaveChangesAsync();

        var grant = await service.IssueAsync(user, CancellationToken.None);
        await service.RevokeAsync(grant.refresh_token, CancellationToken.None);
        var rotatedGrant = await service.RotateAsync(grant.refresh_token, CancellationToken.None);

        dbContext.Set<Neza.Entity.Identity.UserToken>().Should().BeEmpty();
        rotatedGrant.Should().BeNull();
    }

    private static IdentityRefreshTokenService CreateService(WriteDbContext dbContext)
        => new(
            dbContext,
            Options.Create(new JwtSettings
            {
                RefreshTokenLifetimeDays = 30
            }),
            TimeProvider.System);

    private static WriteDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<WriteDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString("N"))
            .Options;

        return new WriteDbContext(options);
    }

    private static User CreateUser(long userId, long tenantId)
    {
        return new User(Sfid.FromInt64(userId), $"user{userId}@example.com", $"User {userId}")
        {
            tenant_id = Sfid.FromInt64(tenantId),
            user_name = $"user{userId}",
            normalized_user_name = User.NormalizeKey($"user{userId}")
        };
    }
}
