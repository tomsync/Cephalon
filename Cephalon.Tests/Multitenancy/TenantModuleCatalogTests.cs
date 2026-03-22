using Cephalon.Core.Multitenancy;
using FluentAssertions;

namespace Cephalon.Tests.Multitenancy;

public sealed class TenantModuleCatalogTests
{
    [Fact]
    public void ExpandWithDependencies_ShouldIncludeTransitiveDependencies()
    {
        var modules = TenantModuleCatalog.ExpandWithDependencies([TenantModuleCatalog.Delivery]);

        modules.Should().BeEquivalentTo(
        [
            TenantModuleCatalog.Delivery,
            TenantModuleCatalog.Logistics,
            TenantModuleCatalog.Sales,
            TenantModuleCatalog.Inventory,
            TenantModuleCatalog.Warehouse,
            TenantModuleCatalog.Catalog,
            TenantModuleCatalog.Crm,
            TenantModuleCatalog.Platform
        ]);
    }

    [Fact]
    public void FindMissingDependencies_ShouldReturnOnlyMissingModules()
    {
        var missing = TenantModuleCatalog.FindMissingDependencies(
        [
            TenantModuleCatalog.Delivery,
            TenantModuleCatalog.Logistics,
            TenantModuleCatalog.Sales
        ]);

        missing.Should().BeEquivalentTo(
        [
            TenantModuleCatalog.Catalog,
            TenantModuleCatalog.Crm,
            TenantModuleCatalog.Inventory,
            TenantModuleCatalog.Warehouse
        ]);
    }

    [Fact]
    public void GetRequired_ShouldThrowForUnknownModule()
    {
        var action = () => TenantModuleCatalog.GetRequired("unknown-module");

        action.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void ExpandWithDependencies_ShouldIncludeProjectManagementFoundation()
    {
        var modules = TenantModuleCatalog.ExpandWithDependencies([TenantModuleCatalog.ProjectManagement]);

        modules.Should().BeEquivalentTo(
        [
            TenantModuleCatalog.ProjectManagement,
            TenantModuleCatalog.Identity,
            TenantModuleCatalog.Calendar,
            TenantModuleCatalog.Platform
        ]);
    }

    [Fact]
    public void ExpandWithDependencies_ShouldIncludePaymentsForPos()
    {
        var modules = TenantModuleCatalog.ExpandWithDependencies([TenantModuleCatalog.Pos]);

        modules.Should().BeEquivalentTo(
        [
            TenantModuleCatalog.Pos,
            TenantModuleCatalog.Payments,
            TenantModuleCatalog.Sales,
            TenantModuleCatalog.Catalog,
            TenantModuleCatalog.Crm,
            TenantModuleCatalog.Platform
        ]);
    }
}
