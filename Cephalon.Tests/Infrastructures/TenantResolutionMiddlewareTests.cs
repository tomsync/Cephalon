using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Moq;

namespace Cephalon.Tests.Infrastructures;

public class TenantResolutionMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_should_skip_registry_lookup_for_control_plane_host()
    {
        var tenantContextAccessor = new TenantContextAccessor();
        var tenantRegistryStore = new Mock<ITenantRegistryStore>(MockBehavior.Strict);
        TenantContext? capturedTenantContext = null;
        var middleware = new TenantResolutionMiddleware(_ =>
        {
            capturedTenantContext = tenantContextAccessor.Current;
            return Task.CompletedTask;
        });
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Host = new HostString("api.lvh.me", 7224);

        var settings = Options.Create(new MultiTenancySettings
        {
            Enabled = true,
            ResolveFromHost = true,
            ControlPlaneHosts = ["localhost", "api.lvh.me", "127.0.0.1"]
        });

        await middleware.InvokeAsync(
            httpContext,
            tenantContextAccessor,
            tenantRegistryStore.Object,
            settings);

        tenantRegistryStore.Verify(
            store => store.ResolveByHostAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);

        capturedTenantContext.Should().NotBeNull();
        capturedTenantContext!.enabled.Should().BeTrue();
        capturedTenantContext.resolved.Should().BeFalse();
        capturedTenantContext.matched_host.Should().Be("api.lvh.me");
    }

    [Fact]
    public async Task InvokeAsync_should_reject_unknown_non_control_plane_host_when_configured()
    {
        var tenantContextAccessor = new TenantContextAccessor();
        var tenantRegistryStore = new Mock<ITenantRegistryStore>();
        tenantRegistryStore
            .Setup(store => store.ResolveByHostAsync("tenant.lvh.me", It.IsAny<CancellationToken>()))
            .ReturnsAsync((TenantContext?)null);

        var middleware = new TenantResolutionMiddleware(_ => Task.CompletedTask);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Host = new HostString("tenant.lvh.me", 7224);
        httpContext.Response.Body = new MemoryStream();

        var settings = Options.Create(new MultiTenancySettings
        {
            Enabled = true,
            ResolveFromHost = true,
            RejectUnknownHosts = true,
            ControlPlaneHosts = ["localhost", "api.lvh.me", "127.0.0.1"]
        });

        await middleware.InvokeAsync(
            httpContext,
            tenantContextAccessor,
            tenantRegistryStore.Object,
            settings);

        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        tenantRegistryStore.Verify(
            store => store.ResolveByHostAsync("tenant.lvh.me", It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
