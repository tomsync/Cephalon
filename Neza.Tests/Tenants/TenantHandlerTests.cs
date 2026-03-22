using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using FluentAssertions;
using Neza.Features.Tenants;
using Snowfake.ix;

namespace Neza.Tests.Tenants;

public sealed class TenantHandlerTests
{
    [Fact]
    public async Task Handle_SetCurrentTenantMembershipCommand_ShouldRequireTenantManager()
    {
        var handler = new TenantHandler();
        var tenantContextAccessor = CreateTenantContextAccessor();
        var abacContext = new FakeAbacContext(
            isAuthenticated: true,
            userId: "user-1",
            roles: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            attributes: new Dictionary<string, string[]>());

        var result = await handler.Handle(
            new SetCurrentTenantMembershipCommand(
                platform_user_id: null,
                email: "member@example.com",
                user_name: "member",
                display_name: "Member User",
                phone_number: null,
                tenant_user_id: null,
                role_names: ["operator"]),
            abacContext,
            tenantContextAccessor,
            new CapturingTenantIdentityManagementService(),
            CancellationToken.None);

        result.status_code.Should().Be(403);
    }

    [Fact]
    public async Task Handle_SetCurrentTenantMembershipCommand_ShouldUpsertMembershipForCurrentTenant()
    {
        var handler = new TenantHandler();
        var tenantContextAccessor = CreateTenantContextAccessor();
        var tenantIdentityManagementService = new CapturingTenantIdentityManagementService();
        var platformUserId = Sfid.FromInt64(3001);
        var abacContext = new FakeAbacContext(
            isAuthenticated: true,
            userId: "admin-1",
            roles: new HashSet<string>(["admin"], StringComparer.OrdinalIgnoreCase),
            attributes: new Dictionary<string, string[]>());

        var result = await handler.Handle(
            new SetCurrentTenantMembershipCommand(
                platform_user_id: platformUserId,
                email: "member@example.com",
                user_name: "member",
                display_name: "Member User",
                phone_number: "0800000000",
                tenant_user_id: "5001",
                is_owner: false,
                status: TenantMembershipStatus.Active,
                role_names: ["operator", "picker"]),
            abacContext,
            tenantContextAccessor,
            tenantIdentityManagementService,
            CancellationToken.None);

        result.status_code.Should().Be(200);
        result.data.platform_user_id.Should().Be(platformUserId.Value);
        result.data.primary_email.Should().Be("member@example.com");
        result.data.role_names.Should().BeEquivalentTo(["operator", "picker"]);

        tenantIdentityManagementService.CapturedRequest.Should().NotBeNull();
        tenantIdentityManagementService.CapturedRequest!.tenant_id.Should().Be(Sfid.FromInt64(41));
        tenantIdentityManagementService.CapturedRequest.platform_user_id.Should().Be(platformUserId);
        tenantIdentityManagementService.CapturedActorUserId.Should().Be("admin-1");
    }

    private static TenantContextAccessor CreateTenantContextAccessor()
    {
        var accessor = new TenantContextAccessor();
        accessor.Current = new TenantContext(
            enabled: true,
            resolved: true,
            tenant_id: Sfid.FromInt64(41),
            slug: "alpha",
            normalized_slug: "alpha",
            display_name: "Alpha",
            owner_user_id: "owner-1",
            matched_host: "alpha.lvh.me",
            is_system_owned_domain: true,
            deployment_mode: TenantDeploymentMode.SharedDatabase,
            database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase));

        return accessor;
    }

    private sealed class FakeAbacContext(
        bool isAuthenticated,
        string? userId,
        IReadOnlySet<string> roles,
        IReadOnlyDictionary<string, string[]> attributes) : IAbacContext
    {
        public string? UserId { get; } = userId;
        public string? TenantId => null;
        public bool IsAuthenticated { get; } = isAuthenticated;
        public bool IsSystem => false;
        public IReadOnlySet<string> Roles { get; } = roles;
        public IReadOnlyDictionary<string, string[]> Attributes { get; } = attributes;

        public bool HasRole(string role)
            => Roles.Contains(role);

        public bool HasAttribute(string key, string? value = null)
        {
            if (!Attributes.TryGetValue(key, out var values))
                return false;

            return value is null || values.Contains(value, StringComparer.Ordinal);
        }
    }

    private sealed class CapturingTenantIdentityManagementService : ITenantIdentityManagementService
    {
        public UpsertTenantMembershipRequest? CapturedRequest { get; private set; }
        public string? CapturedActorUserId { get; private set; }

        public Task<TenantMembershipSnapshot> UpsertMembershipAsync(
            UpsertTenantMembershipRequest request,
            string? actorUserId,
            CancellationToken cancellationToken)
        {
            CapturedRequest = request;
            CapturedActorUserId = actorUserId;

            return Task.FromResult(new TenantMembershipSnapshot(
                membership_id: Sfid.FromInt64(9101),
                tenant_id: request.tenant_id,
                tenant_slug: "alpha",
                tenant_display_name: "Alpha",
                platform_user_id: request.platform_user_id ?? Sfid.FromInt64(9201),
                primary_email: request.email,
                user_name: request.user_name,
                display_name: request.display_name,
                phone_number: request.phone_number,
                tenant_user_id: request.tenant_user_id,
                status: request.status,
                is_owner: request.is_owner,
                is_default_tenant: false,
                role_names: request.role_names ?? []));
        }

        public Task<IReadOnlyList<TenantMembershipSnapshot>> ListTenantMembershipsAsync(Sfid tenantId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantMembershipSnapshot>>([]);

        public Task<IReadOnlyList<TenantMembershipSnapshot>> ListPlatformUserMembershipsAsync(Sfid platformUserId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TenantMembershipSnapshot>>([]);
    }
}
