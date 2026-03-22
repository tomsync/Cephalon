using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Snowfake.ix;
using Snowfake.ix.Abstractions;

namespace Cephalon.Tests.Multitenancy;

public sealed class TenantManagementServiceTests
{
    [Fact]
    public async Task ProvisionTenantAsync_ShouldPersistDefaultAndExpandedModuleSubscriptions()
    {
        var tenantRegistryStore = new Mock<ITenantRegistryStore>();
        tenantRegistryStore
            .Setup(store => store.FindTenantBySlugAsync("alpha", It.IsAny<CancellationToken>()))
            .ReturnsAsync((TenantEntity?)null);
        tenantRegistryStore
            .Setup(store => store.AddTenantAsync(It.IsAny<TenantEntity>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        tenantRegistryStore
            .Setup(store => store.ListModuleSubscriptionsAsync(It.IsAny<Sfid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        tenantRegistryStore
            .Setup(store => store.RemoveModuleSubscriptionsAsync(It.IsAny<Sfid>(), It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var capturedSubscriptions = new List<TenantModuleSubscriptionEntity>();
        tenantRegistryStore
            .Setup(store => store.UpsertModuleSubscriptionAsync(It.IsAny<TenantModuleSubscriptionEntity>(), It.IsAny<CancellationToken>()))
            .Callback<TenantModuleSubscriptionEntity, CancellationToken>((subscription, _) => capturedSubscriptions.Add(subscription))
            .Returns(Task.CompletedTask);
        tenantRegistryStore
            .Setup(store => store.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        tenantRegistryStore
            .Setup(store => store.GetTenantContextAsync(It.IsAny<Sfid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Sfid tenantId, CancellationToken _) => BuildTenantContext(tenantId));

        var service = CreateService(tenantRegistryStore.Object);

        _ = await service.ProvisionTenantAsync(
            new TenantProvisioningRequest(
                name: "Alpha",
                slug: "alpha",
                owner_user_id: "owner-1",
                tier: "pro",
                deployment_mode: TenantDeploymentMode.SharedDatabase,
                subdomains: [],
                custom_domains: [],
                database_routes: [],
                module_subscriptions:
                [
                    new TenantModuleSubscriptionSelection(TenantModuleCatalog.Pos)
                ]),
            actorUserId: "system",
            cancellationToken: CancellationToken.None);

        capturedSubscriptions
            .Select(static subscription => subscription.module_key)
            .Should()
            .BeEquivalentTo(
            [
                TenantModuleCatalog.Platform,
                TenantModuleCatalog.Identity,
                TenantModuleCatalog.Catalog,
                TenantModuleCatalog.Crm,
                TenantModuleCatalog.Sales,
                TenantModuleCatalog.Payments,
                TenantModuleCatalog.Pos
            ]);
    }

    [Fact]
    public async Task SetModuleSubscriptionsAsync_ShouldRemoveSubscriptions_ThatAreNoLongerDesired()
    {
        var tenantId = Sfid.FromInt64(42);
        var tenantRegistryStore = new Mock<ITenantRegistryStore>();
        tenantRegistryStore
            .Setup(store => store.FindTenantAsync(tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TenantEntity
            {
                id = tenantId,
                name = "Alpha",
                slug = "alpha",
                normalized_slug = "alpha"
            });
        tenantRegistryStore
            .Setup(store => store.ListModuleSubscriptionsAsync(tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new TenantModuleSubscriptionEntity { id = Sfid.FromInt64(1), tenant_id = tenantId, module_key = TenantModuleCatalog.Platform, enabled = true },
                new TenantModuleSubscriptionEntity { id = Sfid.FromInt64(2), tenant_id = tenantId, module_key = TenantModuleCatalog.Identity, enabled = true },
                new TenantModuleSubscriptionEntity { id = Sfid.FromInt64(3), tenant_id = tenantId, module_key = TenantModuleCatalog.Catalog, enabled = true },
                new TenantModuleSubscriptionEntity { id = Sfid.FromInt64(4), tenant_id = tenantId, module_key = TenantModuleCatalog.Marketing, enabled = true }
            ]);

        IReadOnlyCollection<string>? removedModuleKeys = null;
        tenantRegistryStore
            .Setup(store => store.RemoveModuleSubscriptionsAsync(tenantId, It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .Callback<Sfid, IReadOnlyCollection<string>, CancellationToken>((_, moduleKeys, _) => removedModuleKeys = moduleKeys)
            .Returns(Task.CompletedTask);
        tenantRegistryStore
            .Setup(store => store.UpsertModuleSubscriptionAsync(It.IsAny<TenantModuleSubscriptionEntity>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        tenantRegistryStore
            .Setup(store => store.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        tenantRegistryStore
            .Setup(store => store.GetTenantContextAsync(tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildTenantContext(tenantId));

        var service = CreateService(tenantRegistryStore.Object);

        _ = await service.SetModuleSubscriptionsAsync(
            tenantId,
            [],
            actorUserId: "system",
            cancellationToken: CancellationToken.None);

        removedModuleKeys.Should().BeEquivalentTo([TenantModuleCatalog.Marketing]);
    }

    private static TenantManagementService CreateService(ITenantRegistryStore tenantRegistryStore)
        => new(
            new TestSfidGenerator(),
            tenantRegistryStore,
            Options.Create(new MultiTenancySettings
            {
                AutoMigrateDedicatedDatabasesOnSwitch = false
            }));

    private static TenantContext BuildTenantContext(Sfid tenantId)
        => new(
            enabled: true,
            resolved: true,
            tenant_id: tenantId,
            slug: "alpha",
            normalized_slug: "alpha",
            display_name: "Alpha",
            owner_user_id: "owner-1",
            matched_host: null,
            is_system_owned_domain: false,
            deployment_mode: TenantDeploymentMode.SharedDatabase,
            database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase));

    private sealed class TestSfidGenerator : ISfidGenerator
    {
        private long _current = 100;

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
