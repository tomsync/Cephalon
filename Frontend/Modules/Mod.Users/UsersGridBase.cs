using Cephalon.Extensions.Models;
using MudBlazor;
using Neza.Contracts.Users;
using Nezaapp.Shared.Infrastrutures.BaseClass;
using Nezaapp.Shared.Services;

namespace Mod.Users;

public class UsersGridBase : DataGridBase<CreateUserFormModel, UserResponse, ApiNezaService>
{
    protected override void OnInitialized()
    {
        Endpoint = "users";
        SearchPlaceholder = "Search users";
        Dense = true;
        Striped = true;
        Bordered = true;
        Hover = true;
        FilterMode = DataGridFilterMode.ColumnFilterMenu;
        LoadingMessage = "Loading users...";
        NoRecordsMessage = "No users found.";

        base.OnInitialized();
    }

    protected override Task<ResultModel<PaginatedResult<UserResponse>>?> RequestPageAsync(
        SieveModel sieve,
        CancellationToken cancellationToken)
        => Api.ListUsersAsync(sieve, cancellationToken);

    protected override CreateUserFormModel MapToFormModel(UserResponse item)
        => new()
        {
            email = item.email,
            display_name = item.display_name,
            bio = item.bio
        };

    protected Task ReloadGridAsync()
        => ReloadAsync();

    protected override string ResolveQueryPropertyName(string propertyName)
        => propertyName switch
        {
            nameof(UserResponse.id) => nameof(UserResponse.id),
            nameof(UserResponse.email) => nameof(UserResponse.email),
            nameof(UserResponse.display_name) => nameof(UserResponse.display_name),
            nameof(UserResponse.bio) => nameof(UserResponse.bio),
            nameof(UserResponse.created_at) => nameof(UserResponse.created_at),
            _ => propertyName
        };
}
