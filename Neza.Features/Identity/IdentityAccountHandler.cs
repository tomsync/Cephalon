using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Neza.Infrastructure.Identity;
using Snowfake.ix;
using Snowfake.ix.Abstractions;

namespace Neza.Features.Identity;

public sealed class IdentityAccountHandler
{
    public async Task<ResultModel<IdentitySessionResponse>> Handle(
        BootstrapAdminCommand command,
        UserManager<User> userManager,
        RoleManager<Role> roleManager,
        IIdentityAccessTokenFactory tokenFactory,
        IIdentityRefreshTokenService refreshTokenService,
        ITenantIdentityManagementService tenantIdentityManagementService,
        ITenantContextAccessor tenantContextAccessor,
        WriteDbContext dbContext,
        ISfidGenerator snowfakeGenerator,
        CancellationToken ct)
    {
        if (await userManager.Users.AnyAsync(ct))
            return IdentityFeatureSupport.Conflict<IdentitySessionResponse>("Bootstrap admin is already configured.");

        if (!await roleManager.RoleExistsAsync(IdentityFeatureSupport.AdminRoleName))
        {
            var createRoleResult = await roleManager.CreateAsync(new Role(snowfakeGenerator.Next<Sfid>(), IdentityFeatureSupport.AdminRoleName));
            if (!createRoleResult.Succeeded)
                return IdentityFeatureSupport.FromIdentityResult<IdentitySessionResponse>(createRoleResult, "Unable to create the bootstrap admin role.");
        }

        var userName = string.IsNullOrWhiteSpace(command.user_name) ? command.email : command.user_name.Trim();
        var uniquenessConflict = await FindIdentityUniquenessConflictAsync(command.email, userName, dbContext, ct);
        if (uniquenessConflict?.email_exists == true)
            return IdentityFeatureSupport.Conflict<IdentitySessionResponse>("Email already exists.");

        if (uniquenessConflict?.user_name_exists == true)
            return IdentityFeatureSupport.Conflict<IdentitySessionResponse>("User name already exists.");

        var user = CreateUser(snowfakeGenerator, command.email, userName, command.display_name, command.phone_number);
        var bootstrapMembership = await UpsertPlatformMembershipAsync(
            user,
            tenantIdentityManagementService,
            tenantContextAccessor,
            actorUserId: user.id.ToString(),
            roleNames: [],
            isOwner: true,
            cancellationToken: ct);
        user.platform_user_id = bootstrapMembership.platform_user_id;

        var createUserResult = await userManager.CreateAsync(user, command.password);
        if (!createUserResult.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentitySessionResponse>(createUserResult, "Unable to create the bootstrap admin account.");

        PersistProfile(command.bio, user.id, dbContext);

        var addRoleResult = await userManager.AddToRoleAsync(user, IdentityFeatureSupport.AdminRoleName);
        if (!addRoleResult.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentitySessionResponse>(addRoleResult, "Unable to assign the bootstrap admin role.");

        _ = await UpsertPlatformMembershipAsync(
            user,
            tenantIdentityManagementService,
            tenantContextAccessor,
            actorUserId: user.id.ToString(),
            roleNames: [IdentityFeatureSupport.AdminRoleName],
            isOwner: true,
            cancellationToken: ct);

        var refreshTokenGrant = await refreshTokenService.IssueAsync(user, ct);
        var response = await IdentityFeatureSupport.BuildSessionResponseAsync(user, userManager, tokenFactory, refreshTokenGrant, dbContext, ct);
        return ResultModel.Created(response);
    }

    public async Task<ResultModel<IdentitySessionResponse>> Handle(
        RegisterIdentityUserCommand command,
        UserManager<User> userManager,
        IIdentityAccessTokenFactory tokenFactory,
        IIdentityRefreshTokenService refreshTokenService,
        ITenantIdentityManagementService tenantIdentityManagementService,
        ITenantContextAccessor tenantContextAccessor,
        WriteDbContext dbContext,
        ISfidGenerator snowfakeGenerator,
        CancellationToken ct)
    {
        var userName = string.IsNullOrWhiteSpace(command.user_name) ? command.email : command.user_name.Trim();

        var uniquenessConflict = await FindIdentityUniquenessConflictAsync(command.email, userName, dbContext, ct);
        if (uniquenessConflict?.email_exists == true)
            return IdentityFeatureSupport.Conflict<IdentitySessionResponse>("Email already exists.");

        if (uniquenessConflict?.user_name_exists == true)
            return IdentityFeatureSupport.Conflict<IdentitySessionResponse>("User name already exists.");

        var user = CreateUser(snowfakeGenerator, command.email, userName, command.display_name, command.phone_number);
        var membership = await UpsertPlatformMembershipAsync(
            user,
            tenantIdentityManagementService,
            tenantContextAccessor,
            actorUserId: user.id.ToString(),
            roleNames: [],
            isOwner: false,
            cancellationToken: ct);
        user.platform_user_id = membership.platform_user_id;

        var createUserResult = await userManager.CreateAsync(user, command.password);
        if (!createUserResult.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentitySessionResponse>(createUserResult, "Unable to register the user.");

        PersistProfile(command.bio, user.id, dbContext);

        var refreshTokenGrant = await refreshTokenService.IssueAsync(user, ct);
        var response = await IdentityFeatureSupport.BuildSessionResponseAsync(user, userManager, tokenFactory, refreshTokenGrant, dbContext, ct);
        return ResultModel.Created(response);
    }

    public async Task<ResultModel<IdentitySessionResponse>> Handle(
        LoginIdentityCommand command,
        UserManager<User> userManager,
        SignInManager<User> signInManager,
        IIdentityAccessTokenFactory tokenFactory,
        IIdentityRefreshTokenService refreshTokenService,
        ITenantIdentityManagementService tenantIdentityManagementService,
        ITenantContextAccessor tenantContextAccessor,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await FindByUserNameOrEmailAsync(command.user_name_or_email, dbContext, ct);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentitySessionResponse>("Invalid credentials.");

        var signInResult = await signInManager.CheckPasswordSignInAsync(user, command.password, lockoutOnFailure: true);
        if (signInResult.IsLockedOut)
            return ResultModel.Fail<IdentitySessionResponse>("Account is locked.", StatusCodes.Status423Locked);

        if (signInResult.IsNotAllowed)
            return IdentityFeatureSupport.Forbidden<IdentitySessionResponse>("Account is not allowed to sign in.");

        if (signInResult.RequiresTwoFactor)
        {
            var twoFactorCompleted = await CompleteTwoFactorLoginAsync(command, user, userManager);
            if (!twoFactorCompleted)
                return IdentityFeatureSupport.Unauthorized<IdentitySessionResponse>("Invalid two-factor code.");
        }
        else if (!signInResult.Succeeded)
        {
            return IdentityFeatureSupport.Unauthorized<IdentitySessionResponse>("Invalid credentials.");
        }

        var syncedMembership = await UpsertPlatformMembershipAsync(
            user,
            tenantIdentityManagementService,
            tenantContextAccessor,
            actorUserId: user.id.ToString(),
            roleNames: (await userManager.GetRolesAsync(user)).ToArray(),
            isOwner: false,
            cancellationToken: ct);

        if (user.platform_user_id != syncedMembership.platform_user_id)
        {
            dbContext.Attach(user);
            user.platform_user_id = syncedMembership.platform_user_id;
            dbContext.Entry(user).Property(x => x.platform_user_id).IsModified = true;
            await dbContext.SaveChangesAsync(ct);
        }

        var refreshTokenGrant = await refreshTokenService.IssueAsync(user, ct);
        var response = await IdentityFeatureSupport.BuildSessionResponseAsync(user, userManager, tokenFactory, refreshTokenGrant, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IReadOnlyList<IdentityMembershipResponse>>> Handle(
        ListCurrentIdentityMembershipsQuery query,
        IAbacContext abacContext,
        UserManager<User> userManager,
        ITenantIdentityManagementService tenantIdentityManagementService,
        CancellationToken ct)
    {
        Sfid? platformUserId = null;
        if (abacContext.Attributes.TryGetValue("platform-user-id", out var platformUserIds))
        {
            var platformUserIdValue = platformUserIds.FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value));
            if (SfidParser.TryParse<Sfid>(platformUserIdValue, out var parsedPlatformUserId))
                platformUserId = parsedPlatformUserId;
        }

        if (!platformUserId.HasValue)
        {
            var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
            platformUserId = user?.platform_user_id;
        }

        if (!platformUserId.HasValue)
            return IdentityFeatureSupport.Unauthorized<IReadOnlyList<IdentityMembershipResponse>>("Authentication is required.");

        var memberships = await tenantIdentityManagementService.ListPlatformUserMembershipsAsync(platformUserId.Value, ct);
        return ResultModel.Ok((IReadOnlyList<IdentityMembershipResponse>)memberships
            .Select(IdentityFeatureSupport.MapMembershipResponse)
            .ToArray());
    }

    public async Task<ResultModel<IdentityUserResponse>> Handle(
        GetCurrentIdentityUserQuery query,
        IAbacContext abacContext,
        UserManager<User> userManager,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityUserResponse>("Authentication is required.");

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(user, userManager, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentitySessionResponse>> Handle(
        RefreshIdentityAccessTokenCommand command,
        UserManager<User> userManager,
        IIdentityAccessTokenFactory tokenFactory,
        IIdentityRefreshTokenService refreshTokenService,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var refreshTokenGrant = await refreshTokenService.RotateAsync(command.refresh_token, ct);
        if (refreshTokenGrant is null)
            return IdentityFeatureSupport.Unauthorized<IdentitySessionResponse>("Refresh token is invalid or expired.");

        var response = await IdentityFeatureSupport.BuildSessionResponseAsync(refreshTokenGrant.user, userManager, tokenFactory, refreshTokenGrant, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityStatusResponse>> Handle(
        LogoutIdentitySessionCommand command,
        IIdentityRefreshTokenService refreshTokenService,
        CancellationToken ct)
    {
        await refreshTokenService.RevokeAsync(command.refresh_token, ct);
        return ResultModel.Ok(new IdentityStatusResponse("Signed out."));
    }

    public async Task<ResultModel<IdentityTokenValueResponse>> Handle(
        GenerateEmailConfirmationTokenCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityTokenValueResponse>("Authentication is required.");

        if (user.email_confirmed)
            return ResultModel.Ok(new IdentityTokenValueResponse("email_confirmation", user.id.Value, null));

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        return ResultModel.Ok(new IdentityTokenValueResponse("email_confirmation", user.id.Value, token));
    }

    public async Task<ResultModel<IdentityUserResponse>> Handle(
        ConfirmIdentityEmailCommand command,
        UserManager<User> userManager,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(command.user_id.ToString());
        if (user is null)
            return IdentityFeatureSupport.NotFound<IdentityUserResponse>("User not found.");

        if (!user.email_confirmed)
        {
            var confirmResult = await userManager.ConfirmEmailAsync(user, command.token);
            if (!confirmResult.Succeeded)
                return IdentityFeatureSupport.FromIdentityResult<IdentityUserResponse>(confirmResult, "Unable to confirm the email.");
        }

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(user, userManager, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityTokenValueResponse>> Handle(
        ForgotIdentityPasswordCommand command,
        UserManager<User> userManager)
    {
        var user = await userManager.FindByEmailAsync(command.email);
        if (user is null || !user.email_confirmed)
            return ResultModel.Ok(new IdentityTokenValueResponse("password_reset", null, null));

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        return ResultModel.Ok(new IdentityTokenValueResponse("password_reset", user.id.Value, token));
    }

    public async Task<ResultModel<IdentityStatusResponse>> Handle(
        ResetIdentityPasswordCommand command,
        UserManager<User> userManager)
    {
        var user = await userManager.FindByEmailAsync(command.email);
        if (user is null)
            return IdentityFeatureSupport.NotFound<IdentityStatusResponse>("User not found.");

        var result = await userManager.ResetPasswordAsync(user, command.token, command.new_password);
        if (!result.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentityStatusResponse>(result, "Unable to reset the password.");

        return ResultModel.Ok(new IdentityStatusResponse("Password reset completed."));
    }

    public async Task<ResultModel<IdentityStatusResponse>> Handle(
        ChangeIdentityPasswordCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityStatusResponse>("Authentication is required.");

        var result = await userManager.ChangePasswordAsync(user, command.current_password, command.new_password);
        if (!result.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentityStatusResponse>(result, "Unable to change the password.");

        return ResultModel.Ok(new IdentityStatusResponse("Password changed."));
    }

    public async Task<ResultModel<IdentityStatusResponse>> Handle(
        SetIdentityPasswordCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityStatusResponse>("Authentication is required.");

        if (await userManager.HasPasswordAsync(user))
            return IdentityFeatureSupport.Conflict<IdentityStatusResponse>("A local password is already configured.");

        var result = await userManager.AddPasswordAsync(user, command.new_password);
        if (!result.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentityStatusResponse>(result, "Unable to set the password.");

        return ResultModel.Ok(new IdentityStatusResponse("Password configured."));
    }

    public async Task<ResultModel<IdentityTokenValueResponse>> Handle(
        GeneratePhoneNumberChangeTokenCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityTokenValueResponse>("Authentication is required.");

        var token = await userManager.GenerateChangePhoneNumberTokenAsync(user, command.new_phone_number.Trim());
        return ResultModel.Ok(new IdentityTokenValueResponse("phone_number_change", user.id.Value, token));
    }

    public async Task<ResultModel<IdentityUserResponse>> Handle(
        ConfirmPhoneNumberChangeCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityUserResponse>("Authentication is required.");

        var result = await userManager.ChangePhoneNumberAsync(user, command.new_phone_number.Trim(), command.token);
        if (!result.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentityUserResponse>(result, "Unable to confirm the phone number change.");

        var response = await IdentityFeatureSupport.BuildUserResponseAsync(user, userManager, dbContext, ct);
        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityAuthenticatorSetupResponse>> Handle(
        BeginAuthenticatorSetupCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager,
        IOptions<JwtSettings> jwtOptions)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityAuthenticatorSetupResponse>("Authentication is required.");

        var resetResult = await userManager.ResetAuthenticatorKeyAsync(user);
        if (!resetResult.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentityAuthenticatorSetupResponse>(resetResult, "Unable to reset the authenticator key.");

        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(key))
            return ResultModel.Fail<IdentityAuthenticatorSetupResponse>("Authenticator key is unavailable.", StatusCodes.Status500InternalServerError);

        var issuer = string.IsNullOrWhiteSpace(jwtOptions.Value.Issuer) ? "neza-api" : jwtOptions.Value.Issuer!;
        var response = new IdentityAuthenticatorSetupResponse(
            IdentityFeatureSupport.FormatAuthenticatorKey(key),
            IdentityFeatureSupport.BuildAuthenticatorUri(issuer, user, key));

        return ResultModel.Ok(response);
    }

    public async Task<ResultModel<IdentityRecoveryCodesResponse>> Handle(
        EnableTwoFactorCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityRecoveryCodesResponse>("Authentication is required.");

        var verificationCode = IdentityFeatureSupport.NormalizeCode(command.verification_code);
        var isValid = await userManager.VerifyTwoFactorTokenAsync(
            user,
            userManager.Options.Tokens.AuthenticatorTokenProvider,
            verificationCode);

        if (!isValid)
            return ResultModel.Fail<IdentityRecoveryCodesResponse>("Invalid authenticator verification code.", StatusCodes.Status400BadRequest);

        var enableResult = await userManager.SetTwoFactorEnabledAsync(user, true);
        if (!enableResult.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentityRecoveryCodesResponse>(enableResult, "Unable to enable two-factor authentication.");

        var recoveryCodes = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10) ?? [])
            .ToArray();
        return ResultModel.Ok(new IdentityRecoveryCodesResponse(recoveryCodes));
    }

    public async Task<ResultModel<IdentityStatusResponse>> Handle(
        DisableTwoFactorCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityStatusResponse>("Authentication is required.");

        if (!user.two_factor_enabled)
            return ResultModel.Ok(new IdentityStatusResponse("Two-factor authentication is already disabled."));

        var disableResult = await userManager.SetTwoFactorEnabledAsync(user, false);
        if (!disableResult.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IdentityStatusResponse>(disableResult, "Unable to disable two-factor authentication.");

        return ResultModel.Ok(new IdentityStatusResponse("Two-factor authentication disabled."));
    }

    public async Task<ResultModel<IdentityRecoveryCodesResponse>> Handle(
        RegenerateRecoveryCodesCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IdentityRecoveryCodesResponse>("Authentication is required.");

        if (!user.two_factor_enabled)
            return IdentityFeatureSupport.Conflict<IdentityRecoveryCodesResponse>("Enable two-factor authentication before generating recovery codes.");

        var recoveryCodes = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10) ?? [])
            .ToArray();
        return ResultModel.Ok(new IdentityRecoveryCodesResponse(recoveryCodes));
    }

    public async Task<ResultModel<IReadOnlyList<IdentityExternalLoginResponse>>> Handle(
        ListCurrentIdentityLoginsQuery query,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IReadOnlyList<IdentityExternalLoginResponse>>("Authentication is required.");

        var logins = await userManager.GetLoginsAsync(user);
        return ResultModel.Ok((IReadOnlyList<IdentityExternalLoginResponse>)IdentityFeatureSupport.MapLogins(logins));
    }

    public async Task<ResultModel<IReadOnlyList<IdentityExternalLoginResponse>>> Handle(
        RemoveCurrentIdentityLoginCommand command,
        IAbacContext abacContext,
        UserManager<User> userManager)
    {
        var user = await IdentityFeatureSupport.FindCurrentUserAsync(abacContext, userManager);
        if (user is null)
            return IdentityFeatureSupport.Unauthorized<IReadOnlyList<IdentityExternalLoginResponse>>("Authentication is required.");

        var logins = await userManager.GetLoginsAsync(user);
        var login = logins.FirstOrDefault(x =>
            string.Equals(x.LoginProvider, command.login_provider, StringComparison.Ordinal) &&
            string.Equals(x.ProviderKey, command.provider_key, StringComparison.Ordinal));

        if (login is null)
            return ResultModel.Ok((IReadOnlyList<IdentityExternalLoginResponse>)IdentityFeatureSupport.MapLogins(logins));

        if (!await userManager.HasPasswordAsync(user) && logins.Count == 1)
            return IdentityFeatureSupport.Conflict<IReadOnlyList<IdentityExternalLoginResponse>>("Configure a local password before removing the last external login.");

        var result = await userManager.RemoveLoginAsync(user, command.login_provider, command.provider_key);
        if (!result.Succeeded)
            return IdentityFeatureSupport.FromIdentityResult<IReadOnlyList<IdentityExternalLoginResponse>>(result, "Unable to remove the external login.");

        var currentLogins = await userManager.GetLoginsAsync(user);
        return ResultModel.Ok((IReadOnlyList<IdentityExternalLoginResponse>)IdentityFeatureSupport.MapLogins(currentLogins));
    }

    private static User CreateUser(ISfidGenerator snowfakeGenerator, string email, string userName, string displayName, string? phoneNumber)
    {
        return new User(snowfakeGenerator.Next<Sfid>(), email, displayName)
        {
            user_name = userName.Trim(),
            normalized_user_name = User.NormalizeKey(userName),
            phone_number = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim()
        };
    }

    private static async Task<TenantMembershipSnapshot> UpsertPlatformMembershipAsync(
        User user,
        ITenantIdentityManagementService tenantIdentityManagementService,
        ITenantContextAccessor tenantContextAccessor,
        string? actorUserId,
        IReadOnlyList<string> roleNames,
        bool isOwner,
        CancellationToken cancellationToken)
    {
        var tenantContext = tenantContextAccessor.Current;
        var tenantId = tenantContext.tenant_id ?? user.tenant_id;

        var resolvedOwner = isOwner
            || (!string.IsNullOrWhiteSpace(tenantContext.owner_user_id)
                && (string.Equals(tenantContext.owner_user_id, user.id.ToString(), StringComparison.Ordinal)
                    || (user.platform_user_id.HasValue && string.Equals(tenantContext.owner_user_id, user.platform_user_id.Value.ToString(), StringComparison.Ordinal))));

        return await tenantIdentityManagementService.UpsertMembershipAsync(
            new UpsertTenantMembershipRequest(
                tenantId,
                user.platform_user_id,
                user.email,
                user.user_name,
                user.display_name,
                user.phone_number,
                user.id.ToString(),
                resolvedOwner,
                is_default_tenant: false,
                status: Cephalon.Core.Contracts.TenantMembershipStatus.Active,
                role_names: roleNames),
            actorUserId,
            cancellationToken);
    }

    private static void PersistProfile(string? bio, Sfid userId, WriteDbContext dbContext)
    {
        if (string.IsNullOrWhiteSpace(bio))
            return;

        dbContext.Set<UserProfile>().Add(new UserProfile(userId, bio));
    }

    private static Task<User?> FindByUserNameOrEmailAsync(
        string userNameOrEmail,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var normalizedValue = User.NormalizeKey(userNameOrEmail);
        return dbContext.Set<User>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                user => user.normalized_user_name == normalizedValue || user.normalized_email == normalizedValue,
                ct);
    }

    private static Task<IdentityUniquenessConflict?> FindIdentityUniquenessConflictAsync(
        string email,
        string userName,
        WriteDbContext dbContext,
        CancellationToken ct)
        => FindIdentityUniquenessConflictCoreAsync(email, userName, dbContext, ct);

    private static async Task<IdentityUniquenessConflict?> FindIdentityUniquenessConflictCoreAsync(
        string email,
        string userName,
        WriteDbContext dbContext,
        CancellationToken ct)
    {
        var normalizedEmail = User.NormalizeKey(email);
        var normalizedUserName = User.NormalizeKey(userName);

        // tenant_id + normalized_email / normalized_user_name are unique, so this stays bounded
        // while avoiding provider translation issues with ordering over projected conflict records.
        var matches = await dbContext.Set<User>()
            .AsNoTracking()
            .Where(user => user.normalized_email == normalizedEmail || user.normalized_user_name == normalizedUserName)
            .Select(user => new
            {
                emailExists = user.normalized_email == normalizedEmail,
                userNameExists = user.normalized_user_name == normalizedUserName
            })
            .Take(2)
            .ToListAsync(ct);

        if (matches.Count == 0)
            return null;

        return new IdentityUniquenessConflict(
            matches.Any(match => match.emailExists),
            matches.Any(match => match.userNameExists));
    }

    private static async Task<bool> CompleteTwoFactorLoginAsync(
        LoginIdentityCommand command,
        User user,
        UserManager<User> userManager)
    {
        if (!string.IsNullOrWhiteSpace(command.recovery_code))
        {
            var result = await userManager.RedeemTwoFactorRecoveryCodeAsync(
                user,
                IdentityFeatureSupport.NormalizeCode(command.recovery_code));

            return result.Succeeded;
        }

        if (string.IsNullOrWhiteSpace(command.two_factor_code))
            return false;

        return await userManager.VerifyTwoFactorTokenAsync(
            user,
            userManager.Options.Tokens.AuthenticatorTokenProvider,
            IdentityFeatureSupport.NormalizeCode(command.two_factor_code));
    }

    private sealed record IdentityUniquenessConflict(
        bool email_exists,
        bool user_name_exists);
}
