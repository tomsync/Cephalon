using Cephalon.Core.Http;
using Cephalon.Core.Interfaces;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Snowfake.ix;

namespace Neza.Features.Identity;

public sealed class IdentityEndpoints : IVersionedEndpoint
{
    public void Map(RouteGroupBuilder versionGroup, int apiVersion)
    {
        var group = versionGroup.MapGroup("/identity")
            .WithTags("Identity");

        group.MapPost("/bootstrap-admin", BootstrapAdminAsync)
                    .WithName($"Identity_BootstrapAdmin_V{apiVersion}")
                    .Produces<IdentitySessionResponse>(
                        StatusCodes.Status201Created,
                        StatusCodes.Status400BadRequest,
                        StatusCodes.Status409Conflict,
                        StatusCodes.Status500InternalServerError);

        group.MapPost("/register", (RegisterIdentityUserRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentitySessionResponse>>(
                    new RegisterIdentityUserCommand(
                        request.email,
                        request.user_name,
                        request.display_name,
                        request.password,
                        request.phone_number,
                        request.bio),
                    ct))
            .WithName($"Identity_Register_V{apiVersion}")
            .Produces<IdentitySessionResponse>(StatusCodes.Status201Created, StatusCodes.Status400BadRequest, StatusCodes.Status409Conflict, StatusCodes.Status500InternalServerError);

        group.MapPost("/login", (LoginIdentityRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentitySessionResponse>>(
                    new LoginIdentityCommand(
                        request.user_name_or_email,
                        request.password,
                        request.two_factor_code,
                        request.recovery_code),
                    ct))
            .WithName($"Identity_Login_V{apiVersion}")
            .Produces<IdentitySessionResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status423Locked, StatusCodes.Status500InternalServerError);

        group.MapPost("/token/refresh", (RefreshIdentityTokenRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentitySessionResponse>>(
                    new RefreshIdentityAccessTokenCommand(request.refresh_token),
                    ct))
            .WithName($"Identity_RefreshToken_V{apiVersion}")
            .Produces<IdentitySessionResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        group.MapPost("/logout", (LogoutIdentityRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityStatusResponse>>(
                    new LogoutIdentitySessionCommand(request.refresh_token),
                    ct))
            .WithName($"Identity_Logout_V{apiVersion}")
            .Produces<IdentityStatusResponse>(StatusCodes.Status200OK, StatusCodes.Status500InternalServerError);

        group.MapPost("/email/confirm", (ConfirmEmailRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityUserResponse>>(
                    new ConfirmIdentityEmailCommand(Sfid.FromInt64(request.user_id), request.token),
                    ct))
            .WithName($"Identity_ConfirmEmail_V{apiVersion}")
            .Produces<IdentityUserResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        group.MapPost("/password/forgot", (ForgotPasswordRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityTokenValueResponse>>(
                    new ForgotIdentityPasswordCommand(request.email),
                    ct))
            .WithName($"Identity_ForgotPassword_V{apiVersion}")
            .Produces<IdentityTokenValueResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status500InternalServerError);

        group.MapPost("/password/reset", (ResetPasswordRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityStatusResponse>>(
                    new ResetIdentityPasswordCommand(request.email, request.token, request.new_password),
                    ct))
            .WithName($"Identity_ResetPassword_V{apiVersion}")
            .Produces<IdentityStatusResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        var authenticated = group.MapGroup(string.Empty)
            .RequireAuthorization();

        authenticated.MapGet("/me", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityUserResponse>>(new GetCurrentIdentityUserQuery(), ct))
            .WithName($"Identity_Me_V{apiVersion}")
            .Produces<IdentityUserResponse>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapGet("/me/memberships", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IReadOnlyList<IdentityMembershipResponse>>>(new ListCurrentIdentityMembershipsQuery(), ct))
            .WithName($"Identity_MeMemberships_V{apiVersion}")
            .Produces<IReadOnlyList<IdentityMembershipResponse>>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/email/confirmation-token", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityTokenValueResponse>>(new GenerateEmailConfirmationTokenCommand(), ct))
            .WithName($"Identity_GenerateEmailConfirmationToken_V{apiVersion}")
            .Produces<IdentityTokenValueResponse>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/password/change", (ChangePasswordRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityStatusResponse>>(
                    new ChangeIdentityPasswordCommand(request.current_password, request.new_password),
                    ct))
            .WithName($"Identity_ChangePassword_V{apiVersion}")
            .Produces<IdentityStatusResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/password/set", (SetPasswordRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityStatusResponse>>(
                    new SetIdentityPasswordCommand(request.new_password),
                    ct))
            .WithName($"Identity_SetPassword_V{apiVersion}")
            .Produces<IdentityStatusResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status409Conflict, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/phone-number/change-token", (GeneratePhoneNumberChangeTokenRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityTokenValueResponse>>(
                    new GeneratePhoneNumberChangeTokenCommand(request.new_phone_number),
                    ct))
            .WithName($"Identity_GeneratePhoneChangeToken_V{apiVersion}")
            .Produces<IdentityTokenValueResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/phone-number/confirm", (ConfirmPhoneNumberChangeRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityUserResponse>>(
                    new ConfirmPhoneNumberChangeCommand(request.new_phone_number, request.token),
                    ct))
            .WithName($"Identity_ConfirmPhoneNumber_V{apiVersion}")
            .Produces<IdentityUserResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/2fa/authenticator/setup", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityAuthenticatorSetupResponse>>(new BeginAuthenticatorSetupCommand(), ct))
            .WithName($"Identity_BeginAuthenticatorSetup_V{apiVersion}")
            .Produces<IdentityAuthenticatorSetupResponse>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/2fa/enable", (EnableTwoFactorRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityRecoveryCodesResponse>>(
                    new EnableTwoFactorCommand(request.verification_code),
                    ct))
            .WithName($"Identity_EnableTwoFactor_V{apiVersion}")
            .Produces<IdentityRecoveryCodesResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/2fa/disable", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityStatusResponse>>(new DisableTwoFactorCommand(), ct))
            .WithName($"Identity_DisableTwoFactor_V{apiVersion}")
            .Produces<IdentityStatusResponse>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/2fa/recovery-codes/regenerate", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityRecoveryCodesResponse>>(new RegenerateRecoveryCodesCommand(), ct))
            .WithName($"Identity_RegenerateRecoveryCodes_V{apiVersion}")
            .Produces<IdentityRecoveryCodesResponse>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status409Conflict, StatusCodes.Status500InternalServerError);

        authenticated.MapGet("/logins", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IReadOnlyList<IdentityExternalLoginResponse>>>(new ListCurrentIdentityLoginsQuery(), ct))
            .WithName($"Identity_ListCurrentLogins_V{apiVersion}")
            .Produces<IReadOnlyList<IdentityExternalLoginResponse>>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status500InternalServerError);

        authenticated.MapPost("/logins/remove", (RemoveCurrentLoginRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IReadOnlyList<IdentityExternalLoginResponse>>>(
                    new RemoveCurrentIdentityLoginCommand(request.login_provider, request.provider_key),
                    ct))
            .WithName($"Identity_RemoveCurrentLogin_V{apiVersion}")
            .Produces<IReadOnlyList<IdentityExternalLoginResponse>>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status409Conflict, StatusCodes.Status500InternalServerError);

        var admin = group.MapGroup("/admin")
            .RequireAuthorization(new AuthorizeAttribute { Roles = IdentityFeatureSupport.AdminRoleName });

        admin.MapGet("/users/{user_id:long}", (long user_id, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityUserResponse>>(new GetIdentityUserByIdQuery(Sfid.FromInt64(user_id)), ct))
            .WithName($"Identity_AdminGetUser_V{apiVersion}")
            .Produces<IdentityUserResponse>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        admin.MapGet("/roles", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IReadOnlyList<IdentityRoleResponse>>>(new ListIdentityRolesQuery(), ct))
            .WithName($"Identity_AdminListRoles_V{apiVersion}")
            .Produces<IReadOnlyList<IdentityRoleResponse>>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status500InternalServerError);

        admin.MapGet("/permissions/catalog", (IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IReadOnlyList<IdentityPermissionModuleResponse>>>(new ListPermissionCatalogQuery(), ct))
            .WithName($"Identity_AdminListPermissionCatalog_V{apiVersion}")
            .Produces<IReadOnlyList<IdentityPermissionModuleResponse>>(StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status500InternalServerError);

        admin.MapPost("/roles", (IdentityRoleRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityRoleResponse>>(new CreateIdentityRoleCommand(request.role_name), ct))
            .WithName($"Identity_AdminCreateRole_V{apiVersion}")
            .Produces<IdentityRoleResponse>(StatusCodes.Status201Created, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status409Conflict, StatusCodes.Status500InternalServerError);

        admin.MapPost("/users/{user_id:long}/roles", (long user_id, IdentityRoleRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityUserResponse>>(new AssignIdentityUserRoleCommand(Sfid.FromInt64(user_id), request.role_name), ct))
            .WithName($"Identity_AdminAssignUserRole_V{apiVersion}")
            .Produces<IdentityUserResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        admin.MapPost("/users/{user_id:long}/roles/remove", (long user_id, IdentityRoleRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityUserResponse>>(new RemoveIdentityUserRoleCommand(Sfid.FromInt64(user_id), request.role_name), ct))
            .WithName($"Identity_AdminRemoveUserRole_V{apiVersion}")
            .Produces<IdentityUserResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        admin.MapPost("/users/{user_id:long}/claims", (long user_id, IdentityClaimRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityUserResponse>>(new AddIdentityUserClaimCommand(Sfid.FromInt64(user_id), request.claim_type, request.claim_value), ct))
            .WithName($"Identity_AdminAddUserClaim_V{apiVersion}")
            .Produces<IdentityUserResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        admin.MapPost("/users/{user_id:long}/claims/remove", (long user_id, IdentityClaimRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityUserResponse>>(new RemoveIdentityUserClaimCommand(Sfid.FromInt64(user_id), request.claim_type, request.claim_value), ct))
            .WithName($"Identity_AdminRemoveUserClaim_V{apiVersion}")
            .Produces<IdentityUserResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);

        admin.MapPost("/roles/claims", (IdentityRoleClaimRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityRoleResponse>>(new AddIdentityRoleClaimCommand(request.role_name, request.claim_type, request.claim_value), ct))
            .WithName($"Identity_AdminAddRoleClaim_V{apiVersion}")
            .Produces<IdentityRoleResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);


        admin.MapPost("/roles/claims/remove", (IdentityRoleClaimRequest request, IMessageExecutor executor, CancellationToken ct)
                => executor.InvokeAsync<ResultModel<IdentityRoleResponse>>(new RemoveIdentityRoleClaimCommand(request.role_name, request.claim_type, request.claim_value), ct))
            .WithName($"Identity_AdminRemoveRoleClaim_V{apiVersion}")
            .Produces<IdentityRoleResponse>(StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);
    }

    /// <summary>
    /// Bootstrap admin account for the current system.
    /// </summary>
    /// <remarks>
    /// - Creates the first administrator user.
    /// - Returns an authenticated session payload.
    /// </remarks>
    /// <returns>Created admin session.</returns>
    private static Task<ResultModel<IdentitySessionResponse>> BootstrapAdminAsync(
        BootstrapAdminRequest request,
        IMessageExecutor executor,
        CancellationToken ct)
        => executor.InvokeAsync<ResultModel<IdentitySessionResponse>>(
            new BootstrapAdminCommand(
                request.email,
                request.user_name,
                request.display_name,
                request.password,
                request.phone_number,
                request.bio),
            ct);
}
