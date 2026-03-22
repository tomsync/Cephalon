using Cephalon.Core.Http;
using Cephalon.Core.Interfaces;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Neza.Features.Tenants;

public sealed class TenantEndpoints : IVersionedEndpoint
{
    public void Map(RouteGroupBuilder versionGroup, int apiVersion)
    {
        var group = versionGroup.MapGroup("/tenants")
            .WithTags("Tenants");

        group.MapGet("/current", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<TenantResponse>>(new GetCurrentTenantQuery(), ct))
            .WithName($"Tenants_GetCurrent_V{apiVersion}")
            .Produces<TenantResponse>(StatusCodes.Status200OK, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        var authenticated = group.MapGroup(string.Empty)
            .RequireAuthorization();

        authenticated.MapPost(string.Empty, (ProvisionTenantRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<TenantResponse>>(
                    new ProvisionTenantCommand(
                        request.name,
                        request.slug,
                        request.owner_user_id,
                        request.tier,
                        request.deployment_mode,
                        request.subdomains,
                        request.custom_domains,
                        request.database_routes.Select(route => new TenantDatabaseRouteCommand(
                            route.database_role,
                            route.provider,
                            route.connection_string_name,
                            route.connection_string,
                            route.database_name,
                            route.enabled)).ToArray(),
                        request.module_subscriptions?.Select(moduleSubscription => new TenantModuleSubscriptionCommand(
                            moduleSubscription.module_key,
                            moduleSubscription.enabled,
                            moduleSubscription.plan_code,
                            moduleSubscription.effective_from,
                            moduleSubscription.effective_until,
                            moduleSubscription.configuration_json)).ToArray()),
                    ct))
            .WithName($"Tenants_Provision_V{apiVersion}")
            .Produces<TenantResponse>(StatusCodes.Status201Created, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status409Conflict, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/current/domains/system", (AddTenantSystemSubdomainsRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<TenantResponse>>(
                    new AddCurrentTenantSystemSubdomainsCommand(request.subdomains),
                    ct))
            .WithName($"Tenants_AddSystemSubdomains_V{apiVersion}")
            .Produces<TenantResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/current/domains/custom", (AddTenantCustomDomainsRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<TenantResponse>>(
                    new AddCurrentTenantCustomDomainsCommand(request.hosts),
                    ct))
            .WithName($"Tenants_AddCustomDomains_V{apiVersion}")
            .Produces<TenantResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/current/deployment/dedicated", (MoveTenantToDedicatedRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<TenantResponse>>(
                    new MoveCurrentTenantToDedicatedCommand(
                        request.database_routes.Select(route => new TenantDatabaseRouteCommand(
                            route.database_role,
                            route.provider,
                            route.connection_string_name,
                            route.connection_string,
                            route.database_name,
                            route.enabled)).ToArray()),
                    ct))
            .WithName($"Tenants_MoveToDedicated_V{apiVersion}")
            .Produces<TenantResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/current/deployment/shared", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<TenantResponse>>(new MoveCurrentTenantToSharedCommand(), ct))
            .WithName($"Tenants_MoveToShared_V{apiVersion}")
            .Produces<TenantResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        authenticated.MapGet("/current/modules", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IReadOnlyList<TenantModuleSubscriptionResponse>>>(new GetCurrentTenantModuleSubscriptionsQuery(), ct))
            .WithName($"Tenants_GetCurrentModules_V{apiVersion}")
            .Produces<IReadOnlyList<TenantModuleSubscriptionResponse>>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        authenticated.MapPut("/current/memberships", (TenantMembershipUpsertRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<TenantMembershipResponse>>(
                    new SetCurrentTenantMembershipCommand(
                        request.platform_user_id.HasValue ? Snowfake.ix.Sfid.FromInt64(request.platform_user_id.Value) : null,
                        request.email,
                        request.user_name,
                        request.display_name,
                        request.phone_number,
                        request.tenant_user_id,
                        request.is_owner,
                        request.status,
                        request.role_names),
                    ct))
            .WithName($"Tenants_SetCurrentMembership_V{apiVersion}")
            .Produces<TenantMembershipResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict, StatusCodes.Status500InternalServerError);

        authenticated.MapGet("/current/memberships", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IReadOnlyList<TenantMembershipResponse>>>(new GetCurrentTenantMembershipsQuery(), ct))
            .WithName($"Tenants_GetCurrentMemberships_V{apiVersion}")
            .Produces<IReadOnlyList<TenantMembershipResponse>>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        authenticated.MapPut("/current/modules", (SetTenantModuleSubscriptionsRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IReadOnlyList<TenantModuleSubscriptionResponse>>>(
                    new SetCurrentTenantModuleSubscriptionsCommand(
                        request.module_subscriptions.Select(moduleSubscription => new TenantModuleSubscriptionCommand(
                            moduleSubscription.module_key,
                            moduleSubscription.enabled,
                            moduleSubscription.plan_code,
                            moduleSubscription.effective_from,
                            moduleSubscription.effective_until,
                            moduleSubscription.configuration_json)).ToArray()),
                    ct))
            .WithName($"Tenants_SetCurrentModules_V{apiVersion}")
            .Produces<IReadOnlyList<TenantModuleSubscriptionResponse>>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);
    }
}
