using Cephalon.Core.Infrastructures;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Neza.Features.Identity;
using Neza.Infrastructure.Identity;
using Snowfake.ix;
using System.Security.Claims;

namespace Neza.Tests.Identity;

public sealed class IdentityFeatureSupportTests
{
    [Fact]
    public async Task BuildUserResponseAsync_ShouldUseTrackedProfile_WhenProfileIsNotYetSaved()
    {
        await using var dbContext = CreateDbContext();
        var user = CreateUser(301, 401);
        dbContext.Set<User>().Add(user);
        await dbContext.SaveChangesAsync();

        dbContext.Set<UserProfile>().Add(new UserProfile(user.id, "Tracked bio"));

        var userManager = new StubUserManager();

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(
            user,
            userManager,
            dbContext,
            CancellationToken.None);

        response.bio.Should().Be("Tracked bio");
    }

    [Fact]
    public async Task BuildSessionResponseAsync_ShouldIncludeRoleClaims_WithoutPerRoleManagerLookups()
    {
        await using var dbContext = CreateDbContext();
        var user = CreateUser(302, 402);
        var role = new Role(Sfid.FromInt64(9001), "admin")
        {
            tenant_id = user.tenant_id
        };

        dbContext.Set<User>().Add(user);
        dbContext.Set<Role>().Add(role);
        dbContext.Set<UserRole>().Add(new UserRole
        {
            user_id = user.id,
            role_id = role.id
        });
        dbContext.Set<RoleClaim>().Add(new RoleClaim
        {
            tenant_id = user.tenant_id,
            role_id = role.id,
            claim_type = "permission",
            claim_value = "users.read"
        });
        await dbContext.SaveChangesAsync();

        var userManager = new StubUserManager(
            roles: ["admin"],
            claims:
            [
                new Claim("department", "ops")
            ]);
        var tokenFactory = new CapturingTokenFactory();

        var response = await IdentityFeatureSupport.BuildSessionResponseAsync(
            user,
            userManager,
            tokenFactory,
            new IdentityRefreshTokenGrant(user, "rt1.sample", DateTimeOffset.UtcNow.AddDays(1)),
            dbContext,
            CancellationToken.None);

        tokenFactory.Roles.Should().BeEquivalentTo(["admin"]);
        tokenFactory.Claims.Should().Contain(claim => claim.Type == "department" && claim.Value == "ops");
        tokenFactory.Claims.Should().Contain(claim => claim.Type == "permission" && claim.Value == "users.read");
        response.access_token.Should().Be("access-token");
    }

    [Fact]
    public async Task BuildSessionResponseAsync_ShouldOnlyIncludeClaimsFromAssignedRoles()
    {
        await using var dbContext = CreateDbContext();
        var user = CreateUser(303, 403);
        var assignedRole = new Role(Sfid.FromInt64(9002), "admin")
        {
            tenant_id = user.tenant_id
        };
        var foreignRole = new Role(Sfid.FromInt64(9003), "admin")
        {
            tenant_id = Sfid.FromInt64(999)
        };

        dbContext.Set<User>().Add(user);
        dbContext.Set<Role>().AddRange(assignedRole, foreignRole);
        dbContext.Set<UserRole>().Add(new UserRole
        {
            user_id = user.id,
            role_id = assignedRole.id
        });
        dbContext.Set<RoleClaim>().AddRange(
            new RoleClaim
            {
                tenant_id = assignedRole.tenant_id,
                role_id = assignedRole.id,
                claim_type = "permission",
                claim_value = "users.read"
            },
            new RoleClaim
            {
                tenant_id = foreignRole.tenant_id,
                role_id = foreignRole.id,
                claim_type = "permission",
                claim_value = "users.write"
            });
        await dbContext.SaveChangesAsync();

        var userManager = new StubUserManager();
        var tokenFactory = new CapturingTokenFactory();

        await IdentityFeatureSupport.BuildSessionResponseAsync(
            user,
            userManager,
            tokenFactory,
            new IdentityRefreshTokenGrant(user, "rt1.sample", DateTimeOffset.UtcNow.AddDays(1)),
            dbContext,
            CancellationToken.None);

        tokenFactory.Claims.Should().Contain(claim => claim.Type == "permission" && claim.Value == "users.read");
        tokenFactory.Claims.Should().NotContain(claim => claim.Type == "permission" && claim.Value == "users.write");
    }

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

    private sealed class StubUserManager : UserManager<User>
    {
        private readonly IList<string> _roles;
        private readonly IList<Claim> _claims;

        public StubUserManager(
            IList<string>? roles = null,
            IList<Claim>? claims = null)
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
            _roles = roles ?? [];
            _claims = claims ?? [];
        }

        public override Task<IList<string>> GetRolesAsync(User user)
            => Task.FromResult(_roles);

        public override Task<IList<Claim>> GetClaimsAsync(User user)
            => Task.FromResult(_claims);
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

    private sealed class CapturingTokenFactory : IIdentityAccessTokenFactory
    {
        public IReadOnlyList<string> Roles { get; private set; } = [];
        public IReadOnlyList<Claim> Claims { get; private set; } = [];

        public IdentityAccessToken Create(User user, IEnumerable<string> roles, IEnumerable<Claim> claims)
        {
            Roles = roles.ToArray();
            Claims = claims.ToArray();

            return new IdentityAccessToken(
                access_token: "access-token",
                token_type: "Bearer",
                expires_at: DateTimeOffset.UtcNow.AddMinutes(5));
        }
    }
}
