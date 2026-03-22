using Cephalon.Extensions.Models;
using Neza.Infrastructure.Users;

namespace Neza.Features.Users;

public sealed class UserQueryHandler
{
    public async Task<UserResponse?> Handle(GetUserByIdQuery query, IUserReadRepository users, CancellationToken ct)
    {
        var model = await users.FindAsync(query.id, ct);
        return model is null ? null : UserMappings.ToResponse(model);
    }

    public async Task<PaginatedResult<UserResponse>> Handle(ListUsersQuery query, IUserReadRepository users, CancellationToken ct)
    {
        var items = await users.ListAsync(query.sieve, ct);
        return UserMappings.ToResponse(items);
    }
}
