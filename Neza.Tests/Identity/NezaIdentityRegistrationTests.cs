using Cephalon.Core.Infrastructures;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Neza.Infrastructure;
using Neza.Infrastructure.Identity;

namespace Neza.Tests.Identity;

public class NezaIdentityRegistrationTests
{
    [Fact]
    public void AddNezaInfrastructure_ShouldRegisterIdentityManagers()
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddOptions();
        services.AddHttpContextAccessor();
        services.AddAuthentication();
        services.AddAuthorization();
        services.AddDbContext<WriteDbContext>(options => options.UseInMemoryDatabase(GuidGenerator.NewString()));
        services.AddNezaInfrastructure();

        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();

        scope.ServiceProvider.GetRequiredService<UserManager<User>>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<RoleManager<Role>>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<SignInManager<User>>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<IAuthenticationSchemeProvider>().Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<IIdentityRefreshTokenService>().Should().NotBeNull();
    }
}
