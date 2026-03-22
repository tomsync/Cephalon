using Cephalon.Core.Http;
using Cephalon.Core.Interfaces;
using Cephalon.Extensions.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Snowfake.ix;

namespace Neza.Features.Users;

public sealed class UsersEndpoints : IVersionedEndpoint
{
    public void Map(RouteGroupBuilder versionGroup, int apiVersion)
    {
        var group = versionGroup.MapGroup("/users")
            .WithTags("Users","Create user","Update user","Delete user","Manage user");

        group.MapPost("/", (HttpContext httpContext, CreateUserRequest request, IMessageExecutor executor, CancellationToken ct)
                => CreateAsync(apiVersion, request, executor, httpContext, ct))
            .WithName($"Users_Create_V{apiVersion}")
            .Produces(StatusCodes.Status201Created, StatusCodes.Status400BadRequest, StatusCodes.Status500InternalServerError);

        group.MapGet("/", ([AsParameters] SieveModel sieve, IMessageExecutor executor, CancellationToken ct)
                => ListAsync(sieve, executor, ct))
            .WithName($"Users_List_V{apiVersion}")
            .Produces(StatusCodes.Status200OK, StatusCodes.Status500InternalServerError);

        group.MapGet("/{id:long}", (long id, IMessageExecutor executor, CancellationToken ct)
                => GetByIdAsync(id, executor, ct))
            .WithName($"Users_GetById_V{apiVersion}")
            .Produces(StatusCodes.Status200OK, StatusCodes.Status404NotFound, StatusCodes.Status500InternalServerError);
    }

    /// <summary>
    /// Creates a user for the requested API version.
    /// </summary>
    /// <remarks>
    /// The response body is wrapped in <c>ResultModel&lt;UserResponse&gt;</c> and the location header points to the newly created resource.
    /// </remarks>
    /// <returns>The created user payload.</returns>
    private static async Task<ResultModel<UserResponse>> CreateAsync(
        int apiVersion,
        CreateUserRequest request,
        IMessageExecutor executor,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var response = await executor.InvokeAsync<UserResponse>(
            new CreateUserCommand(request.email, request.display_name, request.bio),
            ct);

        httpContext.Response.Headers.Location = $"/api/v{apiVersion}/users/{response.id}";
        return ResultModel.Created(response);
    }

    /// <summary>
    /// Returns all users visible to the current API version.
    /// </summary>
    /// <returns>A wrapped collection of users.</returns>
    private static async Task<ResultModel<PaginatedResult<UserResponse>>> ListAsync(
        SieveModel sieve,
        IMessageExecutor executor,
        CancellationToken ct)
    {
        var response = await executor.InvokeAsync<PaginatedResult<UserResponse>>(new ListUsersQuery(sieve), ct);
        return ResultModel.Ok(response);
    }

    /// <summary>
    /// Returns a single user by identifier.
    /// </summary>
    /// <returns>The requested user when found; otherwise a not-found result.</returns>
    private static async Task<ResultModel<UserResponse>> GetByIdAsync(long id, IMessageExecutor executor, CancellationToken ct)
    {
        var response = await executor.InvokeAsync<UserResponse?>(new GetUserByIdQuery(Sfid.FromInt64(id)), ct);
        return response is not null
            ? ResultModel.Ok(response)
            : ResultModel.Fail<UserResponse>("User not found", StatusCodes.Status404NotFound);
    }
}
