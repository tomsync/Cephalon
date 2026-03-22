using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Cephalon.Core.Infrastructures;

public sealed class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext httpContext,
        ITenantContextAccessor tenantContextAccessor,
        ITenantRegistryStore tenantRegistryStore,
        IOptions<MultiTenancySettings> multiTenancyOptions)
    {
        var settings = multiTenancyOptions.Value;
        if (!settings.Enabled || !settings.ResolveFromHost)
        {
            tenantContextAccessor.Current = TenantContext.Disabled;
            await _next(httpContext);
            return;
        }

        var host = NormalizeHost(httpContext.Request.Host.Host);
        if (string.IsNullOrWhiteSpace(host))
        {
            tenantContextAccessor.Current = TenantContext.Unresolved(enabled: true);
            await _next(httpContext);
            return;
        }

        if (IsControlPlaneHost(host, settings.ControlPlaneHosts))
        {
            tenantContextAccessor.Current = TenantContext.Unresolved(enabled: true) with
            {
                matched_host = host
            };

            await _next(httpContext);
            return;
        }

        var tenantContext = await tenantRegistryStore.ResolveByHostAsync(host, httpContext.RequestAborted)
            ?? TenantContext.Unresolved(enabled: true);

        tenantContextAccessor.Current = tenantContext;

        if (!tenantContext.resolved
            && settings.RejectUnknownHosts
            && !IsControlPlaneHost(host, settings.ControlPlaneHosts))
        {
            httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
            await httpContext.Response.WriteAsJsonAsync(new
            {
                message = "Tenant host is not registered."
            }, httpContext.RequestAborted);
            return;
        }

        await _next(httpContext);
    }

    private static bool IsControlPlaneHost(string host, IReadOnlyCollection<string> controlPlaneHosts)
        => controlPlaneHosts.Any(candidate => string.Equals(NormalizeHost(candidate), host, StringComparison.OrdinalIgnoreCase));

    private static string NormalizeHost(string? host)
        => string.IsNullOrWhiteSpace(host)
            ? string.Empty
            : host.Trim().TrimEnd('.').ToLowerInvariant();
}
