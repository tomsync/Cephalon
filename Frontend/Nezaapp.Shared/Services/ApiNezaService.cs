using Cephalon.Extensions.Models;
using Neza.Contracts.Users;
using Nezaapp.Shared.Interfaces;
using Nezaapp.Shared.Models;
using Nezaapp.Shared.Services.BassClass;
using Nezaapp.Shared.Utilities;

namespace Nezaapp.Shared.Services;

public sealed class ApiNezaService : ApiServiceBase, IRestServiceCollection
{
    public ApiNezaService(HttpClient httpClient, IServiceProvider serviceProvider) : base(httpClient, serviceProvider)
    {
        BearerMode = ApiBearerMode.AuthenticatedUser;
    }

    public Task<ResultModel<IdentitySessionResponse>?> LoginAsync(
        LoginIdentityRequest request,
        CancellationToken cancellationToken = default)
        => Post<ResultModel<IdentitySessionResponse>>(
            "identity/login",
            request,
            ApiRequestOptions.WithoutBearer(),
            cancellationToken);

    public Task<ResultModel<IdentitySessionResponse>?> RefreshTokenAsync(
        RefreshIdentityTokenRequest request,
        CancellationToken cancellationToken = default)
        => Post<ResultModel<IdentitySessionResponse>>(
            "identity/token/refresh",
            request,
            ApiRequestOptions.WithoutBearer(),
            cancellationToken);

    public Task<ResultModel<IdentityStatusResponse>?> LogoutAsync(
        LogoutIdentityRequest request,
        CancellationToken cancellationToken = default)
        => Post<ResultModel<IdentityStatusResponse>>(
            "identity/logout",
            request,
            ApiRequestOptions.WithAuthenticatedBearer(),
            cancellationToken);

    public Task<ResultModel<IdentityUserResponse>?> MeAsync(CancellationToken cancellationToken = default)
        => Get<ResultModel<IdentityUserResponse>>(
            "identity/me",
            ApiRequestOptions.WithAuthenticatedBearer(),
            cancellationToken);

    public Task<ResultModel<PaginatedResult<UserResponse>>?> ListUsersAsync(
        SieveModel sieve,
        CancellationToken cancellationToken = default)
        => Get<ResultModel<PaginatedResult<UserResponse>>>(
            SieveQueryStringBuilder.Build("users", sieve),
            cancellationToken: cancellationToken);

    public Task<ResultModel<UserResponse>?> GetUserByIdAsync(long id, CancellationToken cancellationToken = default)
        => Get<ResultModel<UserResponse>>(
            "users",
            id.ToString(),
            cancellationToken: cancellationToken);
}
