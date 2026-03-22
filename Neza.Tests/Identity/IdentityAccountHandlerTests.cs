using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Users;
using Neza.Features.Identity;
using Neza.Infrastructure.Identity;
using Snowfake.ix;
using System.Security.Claims;

namespace Neza.Tests.Identity;

public sealed class IdentityAccountHandlerTests
{
    [Fact]
    public async Task Handle_RegisterIdentityUserCommand_ShouldReturnEmailConflict_OnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = await CreateSqliteDbContextAsync(connection);

        dbContext.Set<User>().Add(CreateUser(401, 501, "taken@example.com", "taken-user"));
        await dbContext.SaveChangesAsync();

        var handler = new IdentityAccountHandler();

        var result = await handler.Handle(
            new RegisterIdentityUserCommand(
                email: "taken@example.com",
                user_name: "another-user",
                display_name: "Taken",
                password: "Password123!",
                phone_number: null,
                bio: null),
            new StubUserManager(),
            new UnusedIdentityAccessTokenFactory(),
            new UnusedRefreshTokenService(),
            new UnusedTenantIdentityManagementService(),
            new TenantContextAccessor(),
            dbContext,
            CreateSfidGenerator(),
            CancellationToken.None);

        result.status_code.Should().Be(409);
        result.message.Should().Be("Email already exists.");
    }

    [Fact]
    public async Task Handle_RegisterIdentityUserCommand_ShouldReturnUserNameConflict_OnSqlite()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = await CreateSqliteDbContextAsync(connection);

        dbContext.Set<User>().Add(CreateUser(402, 502, "first@example.com", "taken-user"));
        await dbContext.SaveChangesAsync();

        var handler = new IdentityAccountHandler();

        var result = await handler.Handle(
            new RegisterIdentityUserCommand(
                email: "different@example.com",
                user_name: "taken-user",
                display_name: "Taken",
                password: "Password123!",
                phone_number: null,
                bio: null),
            new StubUserManager(),
            new UnusedIdentityAccessTokenFactory(),
            new UnusedRefreshTokenService(),
            new UnusedTenantIdentityManagementService(),
            new TenantContextAccessor(),
            dbContext,
            CreateSfidGenerator(),
            CancellationToken.None);

        result.status_code.Should().Be(409);
        result.message.Should().Be("User name already exists.");
    }

    private static async Task<WriteDbContext> CreateSqliteDbContextAsync(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<WriteDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new WriteDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();
        return dbContext;
    }

    private static User CreateUser(long userId, long tenantId, string email, string userName)
    {
        return new User(Sfid.FromInt64(userId), email, $"User {userId}")
        {
            tenant_id = Sfid.FromInt64(tenantId),
            user_name = userName,
            normalized_user_name = User.NormalizeKey(userName)
        };
    }

    private static SfidGenerator CreateSfidGenerator()
        => new(new SfidOptions
        {
            DatacenterId = 1,
            WorkerId = 1
        });

    private sealed class StubUserManager : UserManager<User>
    {
        public StubUserManager()
            : base(
                new StubUserStore(),
                Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
                new PasswordHasher<User>(),
                [],
                [],
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                null!,
                null!)
        {
        }
    }

    private sealed class StubUserStore : IUserStore<User>
    {
        public void Dispose()
        {
        }

        public Task<string> GetUserIdAsync(User user, CancellationToken cancellationToken)
            => Task.FromResult(user.id.ToString());

        public Task<string?> GetUserNameAsync(User user, CancellationToken cancellationToken)
            => Task.FromResult<string?>(user.user_name);

        public Task SetUserNameAsync(User user, string? userName, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<string?> GetNormalizedUserNameAsync(User user, CancellationToken cancellationToken)
            => Task.FromResult<string?>(user.normalized_user_name);

        public Task SetNormalizedUserNameAsync(User user, string? normalizedName, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<IdentityResult> CreateAsync(User user, CancellationToken cancellationToken)
            => Task.FromResult(IdentityResult.Success);

        public Task<IdentityResult> UpdateAsync(User user, CancellationToken cancellationToken)
            => Task.FromResult(IdentityResult.Success);

        public Task<IdentityResult> DeleteAsync(User user, CancellationToken cancellationToken)
            => Task.FromResult(IdentityResult.Success);

        public Task<User?> FindByIdAsync(string userId, CancellationToken cancellationToken)
            => Task.FromResult<User?>(null);

        public Task<User?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
            => Task.FromResult<User?>(null);
    }

    private sealed class UnusedIdentityAccessTokenFactory : IIdentityAccessTokenFactory
    {
        public IdentityAccessToken Create(User user, IEnumerable<string> roles, IEnumerable<Claim> claims)
            => throw new InvalidOperationException("Token factory should not be used when uniqueness validation fails.");
    }

    private sealed class UnusedRefreshTokenService : IIdentityRefreshTokenService
    {
        public Task<IdentityRefreshTokenGrant> IssueAsync(User user, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Refresh token service should not be used when uniqueness validation fails.");

        public Task<IdentityRefreshTokenGrant?> RotateAsync(string refresh_token, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Refresh token service should not be used when uniqueness validation fails.");

        public Task RevokeAsync(string? refresh_token, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Refresh token service should not be used when uniqueness validation fails.");
    }

    private sealed class UnusedTenantIdentityManagementService : ITenantIdentityManagementService
    {
        public Task<TenantMembershipSnapshot> UpsertMembershipAsync(UpsertTenantMembershipRequest request, string? actorUserId, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Tenant identity service should not be used when uniqueness validation fails.");

        public Task<IReadOnlyList<TenantMembershipSnapshot>> ListTenantMembershipsAsync(Sfid tenantId, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Tenant identity service should not be used when uniqueness validation fails.");

        public Task<IReadOnlyList<TenantMembershipSnapshot>> ListPlatformUserMembershipsAsync(Sfid platformUserId, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Tenant identity service should not be used when uniqueness validation fails.");
    }

}
