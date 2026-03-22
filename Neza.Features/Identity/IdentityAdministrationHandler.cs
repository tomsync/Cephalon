using Cephalon.Core.Infrastructures;
using Cephalon.Core.Authorization;
using Cephalon.Core.Interfaces;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Snowfake.ix;
using Snowfake.ix.Abstractions;
using System.Security.Claims;

namespace Neza.Features.Identity;

public sealed class IdentityAdministrationHandler
{
    public async Task<ResultModel<IdentityUserResponse>> Handle(
        GetIdentityUserByIdQuery query,
        UserManager<User> userManager,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(query.user_id.ToString());
        if (user is null)
            return IdentityFeatureSupport.NotFound<IdentityUserResponse>("User not found.");

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(user, userManager, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IReadOnlyList<IdentityRoleResponse>>> Handle(
        ListIdentityRolesQuery query,
        RoleManager<Role> roleManager)
    {
        var roles = await roleManager.Roles
            .OrderBy(x => x.name)
            .ToListAsync();

        var responses = new List<IdentityRoleResponse>(roles.Count);
        foreach (var role in roles)
        {
            responses.Add(await IdentityFeatureSupport.BuildRoleResponseAsync(role, roleManager));
        }

        return ResultModel.Ok((IReadOnlyList<IdentityRoleResponse>)responses);
    }

    public Task<ResultModel<IReadOnlyList<IdentityPermissionModuleResponse>>> Handle(ListPermissionCatalogQuery query)
    {
        var responses = PermissionCatalog.AllModules
            .OrderBy(module => module.display_name, StringComparer.OrdinalIgnoreCase)
            .Select(module => new IdentityPermissionModuleResponse(
                module.module_key,
                module.display_name,
                module.permissions
                    .OrderBy(permission => permission.permission_key, StringComparer.OrdinalIgnoreCase)
                    .Select(permission => new IdentityPermissionResponse(
                        permission.permission_key,
                        permission.display_name,
                        permission.description))
                    .ToArray()))
            .ToArray();

        return Task.FromResult(ResultModel.Ok((IReadOnlyList<IdentityPermissionModuleResponse>)responses));
    }

    public async Task<ResultModel<IdentityRoleResponse>> Handle(
        CreateIdentityRoleCommand command,
        RoleManager<Role> roleManager,
        ISfidGenerator snowfakeGenerator)
    {
        if (await roleManager.RoleExistsAsync(command.role_name))
            return IdentityFeatureSupport.Conflict<IdentityRoleResponse>("Role already exists.");

        var role = new Role(snowfakeGenerator.Next<Sfid>(), command.role_name);
        var result = await roleManager.CreateAsync(role);
        if (!result.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentityRoleResponse>(result, "Unable to create the role.");

        var response = await IdentityFeatureSupport.BuildRoleResponseAsync(role, roleManager);
        return ResultModel.Created(response);
    }

    public async Task<ResultModel<IdentityUserResponse>> Handle(
        AssignIdentityUserRoleCommand command,
        UserManager<User> userManager,
        RoleManager<Role> roleManager,
        ITenantIdentityManagementService tenantIdentityManagementService,
        ITenantContextAccessor tenantContextAccessor,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(command.user_id.ToString());
        if (user is null)
            return IdentityFeatureSupport.NotFound<IdentityUserResponse>("User not found.");

        var role = await roleManager.FindByNameAsync(command.role_name);
        if (role is null)
            return IdentityFeatureSupport.NotFound<IdentityUserResponse>("Role not found.");

        if (!await userManager.IsInRoleAsync(user, role.name))
        {
            var result = await userManager.AddToRoleAsync(user, role.name);
            if (!result.Succeeded)
                return IdentityFeatureSupport.FromIdentityResult<IdentityUserResponse>(result, "Unable to assign the role.");
        }

        await SyncPlatformMembershipRolesAsync(user, userManager, tenantIdentityManagementService, tenantContextAccessor, ct);

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(user, userManager, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityUserResponse>> Handle(
        RemoveIdentityUserRoleCommand command,
        UserManager<User> userManager,
        RoleManager<Role> roleManager,
        ITenantIdentityManagementService tenantIdentityManagementService,
        ITenantContextAccessor tenantContextAccessor,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(command.user_id.ToString());
        if (user is null)
            return IdentityFeatureSupport.NotFound<IdentityUserResponse>("User not found.");

        var role = await roleManager.FindByNameAsync(command.role_name);
        if (role is null)
            return IdentityFeatureSupport.NotFound<IdentityUserResponse>("Role not found.");

        if (await userManager.IsInRoleAsync(user, role.name))
        {
            var result = await userManager.RemoveFromRoleAsync(user, role.name);
            if (!result.Succeeded)
                return IdentityFeatureSupport.FromIdentityResult<IdentityUserResponse>(result, "Unable to remove the role.");
        }

        await SyncPlatformMembershipRolesAsync(user, userManager, tenantIdentityManagementService, tenantContextAccessor, ct);

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(user, userManager, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityUserResponse>> Handle(
        AddIdentityUserClaimCommand command,
        UserManager<User> userManager,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(command.user_id.ToString());
        if (user is null)
            return IdentityFeatureSupport.NotFound<IdentityUserResponse>("User not found.");

        if (TryValidatePermissionClaim<IdentityUserResponse>(command.claim_type, command.claim_value, out var userClaimValidation))
            return userClaimValidation;

        var claim = new Claim(command.claim_type, command.claim_value ?? string.Empty);
        var hasClaim = (await userManager.GetClaimsAsync(user))
            .Any(existing => existing.Type == claim.Type && existing.Value == claim.Value);

        if (!hasClaim)
        {
            var result = await userManager.AddClaimAsync(user, claim);
            if (!result.Succeeded)
                return IdentityFeatureSupport.FromIdentityResult<IdentityUserResponse>(result, "Unable to add the user claim.");
        }

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(user, userManager, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityUserResponse>> Handle(
        RemoveIdentityUserClaimCommand command,
        UserManager<User> userManager,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(command.user_id.ToString());
        if (user is null)
            return IdentityFeatureSupport.NotFound<IdentityUserResponse>("User not found.");

        if (TryValidatePermissionClaim<IdentityUserResponse>(command.claim_type, command.claim_value, out var userClaimValidation))
            return userClaimValidation;

        var claim = new Claim(command.claim_type, command.claim_value ?? string.Empty);
        var hasClaim = (await userManager.GetClaimsAsync(user))
            .Any(existing => existing.Type == claim.Type && existing.Value == claim.Value);

        if (hasClaim)
        {
            var result = await userManager.RemoveClaimAsync(user, claim);
            if (!result.Succeeded)
                return IdentityFeatureSupport.FromIdentityResult<IdentityUserResponse>(result, "Unable to remove the user claim.");
        }

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(user, userManager, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityRoleResponse>> Handle(
        AddIdentityRoleClaimCommand command,
        RoleManager<Role> roleManager)
    {
        var role = await roleManager.FindByNameAsync(command.role_name);
        if (role is null)
            return IdentityFeatureSupport.NotFound<IdentityRoleResponse>("Role not found.");

        if (TryValidatePermissionClaim<IdentityRoleResponse>(command.claim_type, command.claim_value, out var roleClaimValidation))
            return roleClaimValidation;

        var claim = new Claim(command.claim_type, command.claim_value ?? string.Empty);
        var hasClaim = (await roleManager.GetClaimsAsync(role))
            .Any(existing => existing.Type == claim.Type && existing.Value == claim.Value);

        if (!hasClaim)
        {
            var result = await roleManager.AddClaimAsync(role, claim);
            if (!result.Succeeded)
                return IdentityFeatureSupport.FromIdentityResult<IdentityRoleResponse>(result, "Unable to add the role claim.");
        }

        var response = await IdentityFeatureSupport.BuildRoleResponseAsync(role, roleManager);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityRoleResponse>> Handle(
        RemoveIdentityRoleClaimCommand command,
        RoleManager<Role> roleManager)
    {
        var role = await roleManager.FindByNameAsync(command.role_name);
        if (role is null)
            return IdentityFeatureSupport.NotFound<IdentityRoleResponse>("Role not found.");

        if (TryValidatePermissionClaim<IdentityRoleResponse>(command.claim_type, command.claim_value, out var roleClaimValidation))
            return roleClaimValidation;

        var claim = new Claim(command.claim_type, command.claim_value ?? string.Empty);
        var hasClaim = (await roleManager.GetClaimsAsync(role))
            .Any(existing => existing.Type == claim.Type && existing.Value == claim.Value);

        if (hasClaim)
        {
            var result = await roleManager.RemoveClaimAsync(role, claim);
            if (!result.Succeeded)
                return IdentityFeatureSupport.FromIdentityResult<IdentityRoleResponse>(result, "Unable to remove the role claim.");
        }

        var response = await IdentityFeatureSupport.BuildRoleResponseAsync(role, roleManager);
        return ResultModel.Ok(response);
    }

    private static bool TryValidatePermissionClaim<TResponse>(
        string claimType,
        string? claimValue,
        out ResultModel<TResponse> validationResult)
    {
        if (!string.Equals(claimType, PermissionCatalog.ClaimType, StringComparison.OrdinalIgnoreCase))
        {
            validationResult = default!;
            return false;
        }

        if (!PermissionCatalog.IsKnown(claimValue))
        {
            validationResult = ResultModel.Fail<TResponse>(
                $"Unknown permission '{claimValue}'.",
                StatusCodes.Status400BadRequest);
            return true;
        }

        validationResult = default!;
        return false;
    }

    private static async Task SyncPlatformMembershipRolesAsync(
        User user,
        UserManager<User> userManager,
        ITenantIdentityManagementService tenantIdentityManagementService,
        ITenantContextAccessor tenantContextAccessor,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        var tenantId = tenantContext.tenant_id ?? user.tenant_id;
        var roleNames = (await userManager.GetRolesAsync(user)).ToArray();
        var membership = await tenantIdentityManagementService.UpsertMembershipAsync(
            new Cephalon.Core.Multitenancy.UpsertTenantMembershipRequest(
                tenantId,
                user.platform_user_id,
                user.email,
                user.user_name,
                user.display_name,
                user.phone_number,
                user.id.ToString(),
                is_owner: false,
                is_default_tenant: false,
                status: Cephalon.Core.Contracts.TenantMembershipStatus.Active,
                role_names: roleNames),
            actorUserId: user.id.ToString(),
            cancellationToken);

        user.platform_user_id ??= membership.platform_user_id;
    }
}
