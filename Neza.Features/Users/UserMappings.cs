using Cephalon.Extensions.Models;
using Neza.Entity.Users;
using Neza.Infrastructure.Users;

namespace Neza.Features.Users;

internal static class UserMappings
{
    public static UserResponse ToResponse(User user, UserProfile profile)
        => new(user.id.Value, user.email, user.display_name, profile.bio, user.created_at);

    public static UserResponse ToResponse(UserReadModel model)
        => new(model.id, model.email, model.display_name, model.bio, model.created_at);

    public static PaginatedResult<UserResponse> ToResponse(PaginatedResult<UserReadModel> result)
        => new(
            result.list.Select(ToResponse).ToArray(),
            result.total_items,
            result.page_no,
            result.page_size);
}
