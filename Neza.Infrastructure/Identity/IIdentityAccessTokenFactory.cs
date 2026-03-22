using Neza.Entity.Users;
using System.Security.Claims;

namespace Neza.Infrastructure.Identity;

public interface IIdentityAccessTokenFactory
{
    IdentityAccessToken Create(User user, IEnumerable<string> roles, IEnumerable<Claim> claims);
}
