using Cephalon.Extensions.Models;
using Snowfake.ix;

namespace Neza.Infrastructure.Users;

public interface IUserReadRepository
{
    Task<UserReadModel?> FindAsync(Sfid id, CancellationToken ct);
    Task<PaginatedResult<UserReadModel>> ListAsync(SieveModel sieve, CancellationToken ct);
}
