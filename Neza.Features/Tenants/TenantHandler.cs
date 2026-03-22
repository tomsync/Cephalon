using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;
using Cephalon.Extensions.Models;

namespace Neza.Features.Tenants;

public sealed class TenantHandler
{
    public async Task<ResultModel<TenantResponse>> Handle(
        GetCurrentTenantQuery query,
        ITenantContextAccessor tenantContextAccessor,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<TenantResponse>("Tenant is not resolved for the current host.");

        var refreshedTenantContext = await tenantRegistryStore.GetTenantContextAsync(tenantContext.tenant_id.Value, cancellationToken);
        if (refreshedTenantContext is null)
            return TenantFeatureSupport.NotFound<TenantResponse>("Tenant was not found.");

        var response = await TenantFeatureSupport.BuildResponseAsync(refreshedTenantContext, tenantRegistryStore, cancellationToken);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<TenantResponse>> Handle(
        ProvisionTenantCommand command,
        IAbacContext abacContext,
        ITenantManagementService tenantManagementService,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        if (!abacContext.IsAuthenticated)
            return TenantFeatureSupport.Unauthorized<TenantResponse>("Authentication is required.");

        var ownerUserId = TenantFeatureSupport.ResolvePreferredOwnerUserId(abacContext, command.owner_user_id);

        try
        {
            var tenantContext = await tenantManagementService.ProvisionTenantAsync(
                new TenantProvisioningRequest(
                    command.name,
                    command.slug,
                    ownerUserId,
                    command.tier,
                    command.deployment_mode,
                    command.subdomains,
                    command.custom_domains,
                    TenantFeatureSupport.MapDatabaseRoutes(command.database_routes),
                    command.module_subscriptions is null
                        ? null
                        : TenantFeatureSupport.MapModuleSubscriptions(command.module_subscriptions)),
                abacContext.UserId,
                cancellationToken);

            var response = await TenantFeatureSupport.BuildResponseAsync(tenantContext, tenantRegistryStore, cancellationToken);
            return ResultModel.Created(response);
        }
        catch (InvalidOperationException ex)
        {
            return TenantFeatureSupport.MapInvalidOperation<TenantResponse>(ex);
        }
    }

    public async Task<ResultModel<TenantResponse>> Handle(
        AddCurrentTenantSystemSubdomainsCommand command,
        IAbacContext abacContext,
        ITenantContextAccessor tenantContextAccessor,
        ITenantManagementService tenantManagementService,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<TenantResponse>("Tenant is not resolved for the current host.");

        if (!TenantFeatureSupport.CanManageTenant(abacContext, tenantContext))
            return abacContext.IsAuthenticated
                ? TenantFeatureSupport.Forbidden<TenantResponse>("Tenant owner or admin role is required.")
                : TenantFeatureSupport.Unauthorized<TenantResponse>("Authentication is required.");

        try
        {
            var updatedTenantContext = await tenantManagementService.AddSystemSubdomainsAsync(
                tenantContext.tenant_id.Value,
                command.subdomains,
                abacContext.UserId,
                cancellationToken);

            var response = await TenantFeatureSupport.BuildResponseAsync(updatedTenantContext, tenantRegistryStore, cancellationToken);
            return ResultModel.Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            return TenantFeatureSupport.MapInvalidOperation<TenantResponse>(ex);
        }
    }

    public async Task<ResultModel<TenantResponse>> Handle(
        AddCurrentTenantCustomDomainsCommand command,
        IAbacContext abacContext,
        ITenantContextAccessor tenantContextAccessor,
        ITenantManagementService tenantManagementService,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<TenantResponse>("Tenant is not resolved for the current host.");

        if (!TenantFeatureSupport.CanManageTenant(abacContext, tenantContext))
            return abacContext.IsAuthenticated
                ? TenantFeatureSupport.Forbidden<TenantResponse>("Tenant owner or admin role is required.")
                : TenantFeatureSupport.Unauthorized<TenantResponse>("Authentication is required.");

        try
        {
            var updatedTenantContext = await tenantManagementService.AddCustomDomainsAsync(
                tenantContext.tenant_id.Value,
                command.hosts,
                abacContext.UserId,
                cancellationToken);

            var response = await TenantFeatureSupport.BuildResponseAsync(updatedTenantContext, tenantRegistryStore, cancellationToken);
            return ResultModel.Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            return TenantFeatureSupport.MapInvalidOperation<TenantResponse>(ex);
        }
    }

    public async Task<ResultModel<TenantResponse>> Handle(
        MoveCurrentTenantToDedicatedCommand command,
        IAbacContext abacContext,
        ITenantContextAccessor tenantContextAccessor,
        ITenantManagementService tenantManagementService,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<TenantResponse>("Tenant is not resolved for the current host.");

        if (!TenantFeatureSupport.CanManageTenant(abacContext, tenantContext))
            return abacContext.IsAuthenticated
                ? TenantFeatureSupport.Forbidden<TenantResponse>("Tenant owner or admin role is required.")
                : TenantFeatureSupport.Unauthorized<TenantResponse>("Authentication is required.");

        try
        {
            var updatedTenantContext = await tenantManagementService.MoveToDedicatedAsync(
                tenantContext.tenant_id.Value,
                TenantFeatureSupport.MapDatabaseRoutes(command.database_routes),
                abacContext.UserId,
                cancellationToken);

            var response = await TenantFeatureSupport.BuildResponseAsync(updatedTenantContext, tenantRegistryStore, cancellationToken);
            return ResultModel.Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            return TenantFeatureSupport.MapInvalidOperation<TenantResponse>(ex);
        }
    }

    public async Task<ResultModel<TenantResponse>> Handle(
        MoveCurrentTenantToSharedCommand command,
        IAbacContext abacContext,
        ITenantContextAccessor tenantContextAccessor,
        ITenantManagementService tenantManagementService,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<TenantResponse>("Tenant is not resolved for the current host.");

        if (!TenantFeatureSupport.CanManageTenant(abacContext, tenantContext))
            return abacContext.IsAuthenticated
                ? TenantFeatureSupport.Forbidden<TenantResponse>("Tenant owner or admin role is required.")
                : TenantFeatureSupport.Unauthorized<TenantResponse>("Authentication is required.");

        try
        {
            var updatedTenantContext = await tenantManagementService.MoveToSharedAsync(
                tenantContext.tenant_id.Value,
                abacContext.UserId,
                cancellationToken);

            var response = await TenantFeatureSupport.BuildResponseAsync(updatedTenantContext, tenantRegistryStore, cancellationToken);
            return ResultModel.Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            return TenantFeatureSupport.MapInvalidOperation<TenantResponse>(ex);
        }
    }

    public async Task<ResultModel<IReadOnlyList<TenantModuleSubscriptionResponse>>> Handle(
        GetCurrentTenantModuleSubscriptionsQuery query,
        ITenantContextAccessor tenantContextAccessor,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<IReadOnlyList<TenantModuleSubscriptionResponse>>("Tenant is not resolved for the current host.");

        var responses = await TenantFeatureSupport.BuildModuleSubscriptionResponsesAsync(
            tenantContext.tenant_id.Value,
            tenantRegistryStore,
            cancellationToken);

        return ResultModel.Ok(responses);
    }

    public async Task<ResultModel<IReadOnlyList<TenantMembershipResponse>>> Handle(
        GetCurrentTenantMembershipsQuery query,
        IAbacContext abacContext,
        ITenantContextAccessor tenantContextAccessor,
        ITenantIdentityManagementService tenantIdentityManagementService,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<IReadOnlyList<TenantMembershipResponse>>("Tenant is not resolved for the current host.");

        if (!TenantFeatureSupport.CanManageTenant(abacContext, tenantContext))
        {
            return abacContext.IsAuthenticated
                ? TenantFeatureSupport.Forbidden<IReadOnlyList<TenantMembershipResponse>>("Tenant owner or admin role is required.")
                : TenantFeatureSupport.Unauthorized<IReadOnlyList<TenantMembershipResponse>>("Authentication is required.");
        }

        var memberships = await tenantIdentityManagementService.ListTenantMembershipsAsync(
            tenantContext.tenant_id.Value,
            cancellationToken);

        return ResultModel.Ok((IReadOnlyList<TenantMembershipResponse>)memberships
            .Select(TenantFeatureSupport.MapMembershipResponse)
            .ToArray());
    }

    public async Task<ResultModel<TenantMembershipResponse>> Handle(
        SetCurrentTenantMembershipCommand command,
        IAbacContext abacContext,
        ITenantContextAccessor tenantContextAccessor,
        ITenantIdentityManagementService tenantIdentityManagementService,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<TenantMembershipResponse>("Tenant is not resolved for the current host.");

        if (!TenantFeatureSupport.CanManageTenant(abacContext, tenantContext))
        {
            return abacContext.IsAuthenticated
                ? TenantFeatureSupport.Forbidden<TenantMembershipResponse>("Tenant owner or admin role is required.")
                : TenantFeatureSupport.Unauthorized<TenantMembershipResponse>("Authentication is required.");
        }

        try
        {
            var membership = await tenantIdentityManagementService.UpsertMembershipAsync(
                new UpsertTenantMembershipRequest(
                    tenantContext.tenant_id.Value,
                    command.platform_user_id,
                    command.email,
                    command.user_name,
                    command.display_name,
                    command.phone_number,
                    tenant_user_id: command.tenant_user_id,
                    is_owner: command.is_owner,
                    is_default_tenant: false,
                    status: command.status,
                    role_names: command.role_names),
                abacContext.UserId,
                cancellationToken);

            return ResultModel.Ok(TenantFeatureSupport.MapMembershipResponse(membership));
        }
        catch (InvalidOperationException ex)
        {
            return TenantFeatureSupport.MapInvalidOperation<TenantMembershipResponse>(ex);
        }
    }

    public async Task<ResultModel<IReadOnlyList<TenantModuleSubscriptionResponse>>> Handle(
        SetCurrentTenantModuleSubscriptionsCommand command,
        IAbacContext abacContext,
        ITenantContextAccessor tenantContextAccessor,
        ITenantManagementService tenantManagementService,
        ITenantRegistryStore tenantRegistryStore,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        if (!tenantContext.resolved || tenantContext.tenant_id is null)
            return TenantFeatureSupport.NotFound<IReadOnlyList<TenantModuleSubscriptionResponse>>("Tenant is not resolved for the current host.");

        if (!TenantFeatureSupport.CanManageTenant(abacContext, tenantContext))
        {
            return abacContext.IsAuthenticated
                ? TenantFeatureSupport.Forbidden<IReadOnlyList<TenantModuleSubscriptionResponse>>("Tenant owner or admin role is required.")
                : TenantFeatureSupport.Unauthorized<IReadOnlyList<TenantModuleSubscriptionResponse>>("Authentication is required.");
        }

        try
        {
            await tenantManagementService.SetModuleSubscriptionsAsync(
                tenantContext.tenant_id.Value,
                TenantFeatureSupport.MapModuleSubscriptions(command.module_subscriptions),
                abacContext.UserId,
                cancellationToken);

            var responses = await TenantFeatureSupport.BuildModuleSubscriptionResponsesAsync(
                tenantContext.tenant_id.Value,
                tenantRegistryStore,
                cancellationToken);

            return ResultModel.Ok(responses);
        }
        catch (InvalidOperationException ex)
        {
            return TenantFeatureSupport.MapInvalidOperation<IReadOnlyList<TenantModuleSubscriptionResponse>>(ex);
        }
    }
}
