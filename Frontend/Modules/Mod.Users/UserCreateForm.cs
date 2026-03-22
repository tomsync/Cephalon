using Cephalon.Extensions.Models;
using Nezaapp.Shared.Infrastrutures.BaseClass;
using Nezaapp.Shared.Services;
using Neza.Contracts.Users;

namespace Mod.Users;

public class UserCreateForm : FormBase<CreateUserFormModel, UserResponse, ApiNezaService>
{
    protected UsersGrid? _usersGrid;

    protected override void OnInitialized()
    {
        Endpoint = "users";
        SubmitType = SubmitType.Create;
        ClearModelAfterSubmit = true;
        DisplayMessage = "User created successfully.";

        base.OnInitialized();
    }

    protected override object GetSubmitModel()
        => new CreateUserRequest(Model.email, Model.display_name, Model.bio);

    protected Task SubmitFormAsync()
        => HandleSubmitAsync();

    protected Task ResetFormAsync()
        => ResetAsync();

    protected override async Task OnSubmitSucceededAsync(ResultModel<UserResponse> result, CancellationToken cancellationToken)
    {
        if (_usersGrid is not null)
            await _usersGrid.ReloadAsync(cancellationToken: cancellationToken);
    }
}
