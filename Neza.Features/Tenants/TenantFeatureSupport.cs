using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Http;
using Snowfake.ix;

namespace Neza.Features.Tenants;

internal static class TenantFeatureSupport
{
    private const string AdminRoleName = "admin";

    public static ResultModel<TResponse> Unauthorized<TResponse>(string message)
        => ResultModel.Fail<TResponse>(message, StatusCodes.Status401Unauthorized);

    public static ResultModel<TResponse> Forbidden<TResponse>(string message)
        => ResultModel.Fail<TResponse>(message, StatusCodes.Status403Forbidden);

    public static ResultModel<TResponse> NotFound<TResponse>(string message)
        => ResultModel.Fail<TResponse>(message, StatusCodes.Status404NotFound);

    public static ResultModel<TResponse> MapInvalidOperation<TResponse>(InvalidOperationException exception)
    {
        var statusCode = exception.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase)
            ? StatusCodes.Status409Conflict
            : StatusCodes.Status400BadRequest;

        return ResultModel.Fail<TResponse>(exception.Message, statusCode);
    }

    public static bool CanManageTenant(IAbacContext abacContext, TenantContext tenantContext)
    {
        if (!abacContext.IsAuthenticated || tenantContext.tenant_id is null)
            return false;

        if (abacContext.HasRole(AdminRoleName))
            return true;

        if (!string.IsNullOrWhiteSpace(abacContext.UserId)
            && string.Equals(abacContext.UserId, tenantContext.owner_user_id, StringComparison.Ordinal))
            return true;

        return abacContext.HasAttribute("platform-user-id", tenantContext.owner_user_id);
    }

    public static string? ResolvePreferredOwnerUserId(IAbacContext abacContext, string? requestedOwnerUserId)
    {
        if (abacContext.HasRole(AdminRoleName) && !string.IsNullOrWhiteSpace(requestedOwnerUserId))
            return requestedOwnerUserId;

        if (abacContext.Attributes.TryGetValue("platform-user-id", out var platformUserIds))
        {
            var platformUserId = platformUserIds.FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value));
            if (!string.IsNullOrWhiteSpace(platformUserId))
                return platformUserId;
        }

        return abacContext.UserId;
    }

    public static async Task<TenantResponse> BuildResponseAsync(
        TenantContext tenantContext,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.tenant_id
            ?? throw new InvalidOperationException("Tenant context does not contain a tenant id.");

        var domains = await tenantRegistryStore.ListDomainsAsync(tenantId, cancellationToken);

        var domainResponses = domains
            .Select(domain => new TenantDomainResponse(
                domain.id.Value,
                domain.host,
                domain.kind,
                domain.is_primary,
                domain.is_verified,
                domain.is_system_owned))
            .ToArray();

        var databaseRouteResponses = tenantContext.database_routes.Values
            .OrderBy(route => route.database_role, StringComparer.OrdinalIgnoreCase)
            .Select(route => new TenantDatabaseRouteResponse(
                route.database_role,
                route.provider,
                route.connection_string_name,
                route.database_name,
                route.enabled))
            .ToArray();

        var moduleSubscriptionResponses = await BuildModuleSubscriptionResponsesAsync(tenantId, tenantRegistryStore, cancellationToken);

        return new TenantResponse(
            tenantId.Value,
            tenantContext.slug,
            tenantContext.display_name,
            tenantContext.owner_user_id,
            tenantContext.matched_host,
            tenantContext.deployment_mode,
            tenantContext.uses_dedicated_database,
            domainResponses,
            databaseRouteResponses,
            moduleSubscriptionResponses);
    }

    public static IReadOnlyList<TenantDatabaseRoute> MapDatabaseRoutes(IEnumerable<TenantDatabaseRouteCommand> databaseRoutes)
        => databaseRoutes
            .Select(route => new TenantDatabaseRoute(
                route.database_role,
                route.provider,
                route.connection_string_name,
                route.connection_string,
                route.database_name,
                route.enabled))
            .ToArray();

    public static IReadOnlyList<TenantModuleSubscriptionSelection> MapModuleSubscriptions(IEnumerable<TenantModuleSubscriptionCommand> moduleSubscriptions)
        => moduleSubscriptions
            .Select(moduleSubscription => new TenantModuleSubscriptionSelection(
                moduleSubscription.module_key,
                moduleSubscription.enabled,
                moduleSubscription.plan_code,
                moduleSubscription.effective_from,
                moduleSubscription.effective_until,
                moduleSubscription.configuration_json))
            .ToArray();

    public static async Task<IReadOnlyList<TenantModuleSubscriptionResponse>> BuildModuleSubscriptionResponsesAsync(
        Sfid tenantId,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var subscriptions = await tenantRegistryStore.ListModuleSubscriptionsAsync(tenantId, cancellationToken);
        var subscriptionsByModuleKey = subscriptions.ToDictionary(
            subscription => TenantModuleCatalog.Normalize(subscription.module_key),
            StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;

        return TenantModuleCatalog.All
            .OrderByDescending(static module => module.is_foundation)
            .ThenBy(static module => module.display_name, StringComparer.OrdinalIgnoreCase)
            .Select(module =>
            {
                subscriptionsByModuleKey.TryGetValue(module.module_key, out var subscription);

                var isCurrentlyEffective = subscription is not null
                    && (subscription.effective_from is null || subscription.effective_from <= now)
                    && (subscription.effective_until is null || subscription.effective_until >= now);
                var enabled = subscription is not null
                    ? subscription.enabled && isCurrentlyEffective
                    : module.enabled_by_default;

                return new TenantModuleSubscriptionResponse(
                    module.module_key,
                    module.display_name,
                    enabled,
                    module.enabled_by_default,
                    module.is_foundation,
                    module.dependencies,
                    subscription?.plan_code,
                    subscription?.effective_from,
                    subscription?.effective_until,
                    subscription?.configuration_json);
            })
            .ToArray();
    }

    public static TenantMembershipResponse MapMembershipResponse(TenantMembershipSnapshot membership)
        => new(
            membership.membership_id.Value,
            membership.tenant_id.Value,
            membership.platform_user_id.Value,
            membership.primary_email,
            membership.user_name,
            membership.display_name,
            membership.phone_number,
            membership.tenant_user_id,
            membership.status,
            membership.is_owner,
            membership.is_default_tenant,
            membership.role_names);
}
