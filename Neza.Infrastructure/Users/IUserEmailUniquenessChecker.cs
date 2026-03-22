namespace Neza.Infrastructure.Users;

public interface IUserEmailUniquenessChecker
{
    Task<bool> ExistsByEmailAsync(string email, CancellationToken ct);
}
