using Cephalon.Extensions;
using Snowfake.ix;

namespace Neza.Infrastructure.Users;

public sealed record UserReadModel(
    [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] long id,
    [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] string email,
    [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] string display_name,
    [property: Sieve(CanFilter = true, CanSort = true, CanSearch = true)] string? bio,
    [property: Sieve(CanFilter = true, CanSort = true)] DateTimeOffset created_at);
