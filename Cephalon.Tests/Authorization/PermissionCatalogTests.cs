using Cephalon.Core.Authorization;
using Cephalon.Core.Multitenancy;
using FluentAssertions;

namespace Cephalon.Tests.Authorization;

public sealed class PermissionCatalogTests
{
    [Fact]
    public void AllPermissions_ShouldHaveUniqueKeys()
    {
        PermissionCatalog.AllPermissions
            .Select(static permission => permission.permission_key)
            .Should()
            .OnlyHaveUniqueItems();
    }

    [Fact]
    public void AllModules_ShouldReferenceKnownTenantModules()
    {
        PermissionCatalog.AllModules
            .Select(static module => module.module_key)
            .Should()
            .OnlyContain(moduleKey => TenantModuleCatalog.IsKnown(moduleKey));
    }

    [Theory]
    [InlineData("payments.capture")]
    [InlineData("project_management.project.manage")]
    [InlineData("finance.tax.manage")]
    public void IsKnown_ShouldReturnTrue_ForCatalogPermissions(string permissionKey)
    {
        PermissionCatalog.IsKnown(permissionKey).Should().BeTrue();
    }
}
