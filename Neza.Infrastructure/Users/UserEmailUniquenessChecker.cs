using Microsoft.Extensions.DependencyInjection;

namespace Neza.Infrastructure.Users;

public sealed class UserEmailUniquenessChecker : IUserEmailUniquenessChecker
{
    private readonly IServiceScopeFactory _serviceScopeFactory;

    public UserEmailUniquenessChecker(IServiceScopeFactory serviceScopeFactory)
    {
        _serviceScopeFactory = serviceScopeFactory;
    }

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken ct)
    {
        await using var scope = _serviceScopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserWriteRepository>();
        return await users.ExistsByEmailAsync(email, ct);
    }
}
