using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using FluentAssertions;
using Snowfake.ix;
using Snowfake.ix.Abstractions;

namespace Cephalon.Tests.Multitenancy;

public sealed class TenantIdentityManagementServiceTests
{
    [Fact]
    public async Task UpsertMembershipAsync_ShouldCreatePlatformUserMembershipAndRoleAssignments()
    {
        var tenantId = Sfid.FromInt64(42);
        var store = new InMemoryTenantRegistryStore();
        store.AddTenant(new TenantEntity
        {
            id = tenantId,
            name = "Alpha",
            slug = "alpha",
            normalized_slug = "alpha"
        });

        var service = CreateService(store);

        var snapshot = await service.UpsertMembershipAsync(
            new UpsertTenantMembershipRequest(
                tenantId,
                platform_user_id: null,
                email: "owner@example.com",
                user_name: "owner",
                display_name: "Owner User",
                phone_number: "0811111111",
                tenant_user_id: "1001",
                is_owner: true,
                is_default_tenant: true,
                status: TenantMembershipStatus.Active,
                role_names: ["admin", "operator"]),
            actorUserId: "system",
            cancellationToken: CancellationToken.None);

        snapshot.primary_email.Should().Be("owner@example.com");
        snapshot.is_owner.Should().BeTrue();
        snapshot.is_default_tenant.Should().BeTrue();
        snapshot.role_names.Should().BeEquivalentTo(["admin", "operator"]);

        store.PlatformUsers.Should().ContainSingle();
        store.PlatformUsers[0].default_tenant_id.Should().Be(tenantId);

        store.Memberships.Should().ContainSingle();
        store.Memberships[0].tenant_user_id.Should().Be("1001");
        store.Memberships[0].is_owner.Should().BeTrue();

        store.RoleAssignments
            .Select(static assignment => assignment.role_name)
            .Should()
            .BeEquivalentTo(["admin", "operator"]);
    }

    [Fact]
    public async Task UpsertMembershipAsync_ShouldAssignTenantOwnerAndEnsureAdminRole()
    {
        var tenantId = Sfid.FromInt64(43);
        var store = new InMemoryTenantRegistryStore();
        store.AddTenant(new TenantEntity
        {
            id = tenantId,
            name = "Owner Tenant",
            slug = "owner-tenant",
            normalized_slug = "owner-tenant"
        });

        var service = CreateService(store);

        var snapshot = await service.UpsertMembershipAsync(
            new UpsertTenantMembershipRequest(
                tenantId,
                platform_user_id: null,
                email: "boss@example.com",
                user_name: "boss",
                display_name: "Boss User",
                phone_number: null,
                tenant_user_id: null,
                is_owner: true,
                role_names: ["operator"]),
            actorUserId: "system",
            cancellationToken: CancellationToken.None);

        snapshot.is_owner.Should().BeTrue();
        snapshot.role_names.Should().BeEquivalentTo(["admin", "operator"]);
        store.Tenants.Single().owner_user_id.Should().Be(snapshot.platform_user_id.ToString());
    }

    [Fact]
    public async Task UpsertMembershipAsync_ShouldRejectRemovedOwnerMembership()
    {
        var tenantId = Sfid.FromInt64(44);
        var store = new InMemoryTenantRegistryStore();
        store.AddTenant(new TenantEntity
        {
            id = tenantId,
            name = "Removed Owner Tenant",
            slug = "removed-owner-tenant",
            normalized_slug = "removed-owner-tenant"
        });

        var service = CreateService(store);

        var act = () => service.UpsertMembershipAsync(
            new UpsertTenantMembershipRequest(
                tenantId,
                platform_user_id: null,
                email: "removed-owner@example.com",
                user_name: "removed-owner",
                display_name: "Removed Owner",
                phone_number: null,
                tenant_user_id: null,
                is_owner: true,
                status: TenantMembershipStatus.Removed,
                role_names: ["admin"]),
            actorUserId: "system",
            cancellationToken: CancellationToken.None);

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*owner membership cannot be marked as removed*");
    }

    [Fact]
    public async Task ListPlatformUserMembershipsAsync_ShouldIncludeTenantMetadataAndDefaultOrdering()
    {
        var platformUserId = Sfid.FromInt64(500);
        var tenantA = new TenantEntity
        {
            id = Sfid.FromInt64(51),
            name = "Beta",
            slug = "beta",
            normalized_slug = "beta"
        };
        var tenantB = new TenantEntity
        {
            id = Sfid.FromInt64(52),
            name = "Gamma",
            slug = "gamma",
            normalized_slug = "gamma"
        };

        var store = new InMemoryTenantRegistryStore();
        store.AddTenant(tenantA);
        store.AddTenant(tenantB);
        store.PlatformUsers.Add(new PlatformUserEntity
        {
            id = platformUserId,
            primary_email = "member@example.com",
            normalized_primary_email = "member@example.com",
            user_name = "member",
            normalized_user_name = "MEMBER",
            display_name = "Member User",
            default_tenant_id = tenantB.id,
            created_at = DateTimeOffset.UtcNow
        });
        store.Memberships.AddRange(
        [
            new TenantMembershipEntity
            {
                id = Sfid.FromInt64(601),
                tenant_id = tenantA.id,
                platform_user_id = platformUserId,
                status = TenantMembershipStatus.Active,
                created_at = DateTimeOffset.UtcNow
            },
            new TenantMembershipEntity
            {
                id = Sfid.FromInt64(602),
                tenant_id = tenantB.id,
                platform_user_id = platformUserId,
                status = TenantMembershipStatus.Active,
                created_at = DateTimeOffset.UtcNow
            }
        ]);

        var service = CreateService(store);

        var memberships = await service.ListPlatformUserMembershipsAsync(platformUserId, CancellationToken.None);

        memberships.Should().HaveCount(2);
        memberships[0].tenant_id.Should().Be(tenantB.id);
        memberships[0].tenant_slug.Should().Be("gamma");
        memberships[0].is_default_tenant.Should().BeTrue();
        memberships[1].tenant_slug.Should().Be("beta");
    }

    private static TenantIdentityManagementService CreateService(ITenantRegistryStore tenantRegistryStore)
        => new(
            new TestSfidGenerator(),
            tenantRegistryStore,
            TimeProvider.System);

    private sealed class InMemoryTenantRegistryStore : ITenantRegistryStore
    {
        public List<TenantEntity> Tenants { get; } = [];
        public List<PlatformUserEntity> PlatformUsers { get; } = [];
        public List<TenantMembershipEntity> Memberships { get; } = [];
        public List<TenantRoleAssignmentEntity> RoleAssignments { get; } = [];

        public void AddTenant(TenantEntity tenant)
            => Tenants.Add(tenant);

        public Task<TenantContext?> ResolveByHostAsync(string host, CancellationToken cancellationToken)
            => Task.FromResult<TenantContext?>(null);

        public Task<TenantContext?> GetTenantContextAsync(Sfid tenantId, CancellationToken cancellationToken)
        {
            var tenant = Tenants.FirstOrDefault(x => x.id == tenantId);
            if (tenant is null)
                return Task.FromResult<TenantContext?>(null);

            return Task.FromResult<TenantContext?>(new TenantContext(
                enabled: true,
                resolved: true,
                tenant_id: tenant.id,
                slug: tenant.slug,
                normalized_slug: tenant.normalized_slug,
                display_name: tenant.name,
                owner_user_id: tenant.owner_user_id,
                matched_host: null,
                is_system_owned_domain: false,
                deployment_mode: tenant.deployment_mode,
                database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase)));
        }

        public Task<IReadOnlyList<TenantContext>> ListDedicatedTenantsAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantContext>>([]);

        public Task<PlatformUserEntity?> FindPlatformUserAsync(Sfid platformUserId, CancellationToken cancellationToken)
            => Task.FromResult(PlatformUsers.FirstOrDefault(x => x.id == platformUserId));

        public Task<PlatformUserEntity?> FindPlatformUserByEmailAsync(string email, CancellationToken cancellationToken)
            => Task.FromResult(PlatformUsers.FirstOrDefault(x => x.normalized_primary_email == email.Trim().ToLowerInvariant()));

        public Task<PlatformUserEntity?> FindPlatformUserByUserNameAsync(string userName, CancellationToken cancellationToken)
            => Task.FromResult(PlatformUsers.FirstOrDefault(x => x.normalized_user_name == userName.Trim().ToUpperInvariant()));

        public Task<IReadOnlyList<PlatformUserEntity>> ListPlatformUsersAsync(IReadOnlyCollection<Sfid> platformUserIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<PlatformUserEntity>>(PlatformUsers.Where(x => platformUserIds.Contains(x.id)).ToArray());

        public Task<TenantEntity?> FindTenantAsync(Sfid tenantId, CancellationToken cancellationToken)
            => Task.FromResult(Tenants.FirstOrDefault(x => x.id == tenantId));

        public Task<TenantEntity?> FindTenantBySlugAsync(string slug, CancellationToken cancellationToken)
            => Task.FromResult(Tenants.FirstOrDefault(x => x.normalized_slug == slug.Trim().ToLowerInvariant()));

        public Task<TenantMembershipEntity?> FindTenantMembershipAsync(Sfid tenantId, Sfid platformUserId, CancellationToken cancellationToken)
            => Task.FromResult(Memberships.FirstOrDefault(x => x.tenant_id == tenantId && x.platform_user_id == platformUserId));

        public Task<IReadOnlyList<TenantMembershipEntity>> ListTenantMembershipsAsync(Sfid tenantId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantMembershipEntity>>(Memberships.Where(x => x.tenant_id == tenantId).ToArray());

        public Task<IReadOnlyList<TenantMembershipEntity>> ListUserMembershipsAsync(Sfid platformUserId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantMembershipEntity>>(Memberships.Where(x => x.platform_user_id == platformUserId).ToArray());

        public Task<IReadOnlyList<TenantDomainEntity>> ListDomainsAsync(Sfid tenantId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantDomainEntity>>([]);

        public Task<IReadOnlyList<TenantDatabaseMappingEntity>> ListDatabaseMappingsAsync(Sfid tenantId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantDatabaseMappingEntity>>([]);

        public Task<IReadOnlyList<TenantModuleSubscriptionEntity>> ListModuleSubscriptionsAsync(Sfid tenantId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantModuleSubscriptionEntity>>([]);

        public Task<IReadOnlyList<TenantRoleAssignmentEntity>> ListRoleAssignmentsAsync(IReadOnlyCollection<Sfid> tenantMembershipIds, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantRoleAssignmentEntity>>(RoleAssignments.Where(x => tenantMembershipIds.Contains(x.tenant_membership_id)).ToArray());

        public Task AddTenantAsync(TenantEntity tenant, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task AddDomainAsync(TenantDomainEntity tenantDomain, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task UpsertPlatformUserAsync(PlatformUserEntity platformUser, CancellationToken cancellationToken)
        {
            var existing = PlatformUsers.FirstOrDefault(x => x.id == platformUser.id);
            if (existing is null)
            {
                PlatformUsers.Add(platformUser);
            }
            else
            {
                PlatformUsers.Remove(existing);
                PlatformUsers.Add(platformUser);
            }

            return Task.CompletedTask;
        }

        public Task UpsertTenantMembershipAsync(TenantMembershipEntity tenantMembership, CancellationToken cancellationToken)
        {
            var existing = Memberships.FirstOrDefault(x => x.tenant_id == tenantMembership.tenant_id && x.platform_user_id == tenantMembership.platform_user_id);
            if (existing is null)
            {
                Memberships.Add(tenantMembership);
            }
            else
            {
                Memberships.Remove(existing);
                Memberships.Add(tenantMembership);
            }

            return Task.CompletedTask;
        }

        public Task RemoveDomainAsync(Sfid domainId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task UpsertDatabaseMappingAsync(TenantDatabaseMappingEntity databaseMapping, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task UpsertModuleSubscriptionAsync(TenantModuleSubscriptionEntity moduleSubscription, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task RemoveDatabaseMappingsAsync(Sfid tenantId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task RemoveModuleSubscriptionsAsync(Sfid tenantId, IReadOnlyCollection<string> moduleKeys, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task ReplaceRoleAssignmentsAsync(
            Sfid tenantMembershipId,
            Sfid tenantId,
            Sfid platformUserId,
            IReadOnlyCollection<string> roleNames,
            string? actorUserId,
            DateTimeOffset timestamp,
            CancellationToken cancellationToken)
        {
            RoleAssignments.RemoveAll(x => x.tenant_membership_id == tenantMembershipId);
            RoleAssignments.AddRange(roleNames.Select(roleName => new TenantRoleAssignmentEntity
            {
                id = Sfid.FromInt64(roleName.GetHashCode(StringComparison.OrdinalIgnoreCase) & int.MaxValue),
                tenant_membership_id = tenantMembershipId,
                tenant_id = tenantId,
                platform_user_id = platformUserId,
                role_name = roleName,
                normalized_role_name = roleName.Trim().ToUpperInvariant(),
                created_at = timestamp,
                created_by = actorUserId
            }));

            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class TestSfidGenerator : ISfidGenerator
    {
        private long _current = 1000;

        public long NextId()
            => ++_current;

        public TId Next<TId>()
            where TId : struct, ISfid<TId>
            => typeof(TId) == typeof(Sfid)
                ? (TId)(object)Sfid.FromInt64(NextId())
                : throw new NotSupportedException($"Unsupported typed id '{typeof(TId).Name}'.");

        public SfidParts Decompose(long value)
            => throw new NotSupportedException();
    }
}
