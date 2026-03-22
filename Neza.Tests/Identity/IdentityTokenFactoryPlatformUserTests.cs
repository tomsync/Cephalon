using Cephalon.Core.Models.Settings;
using FluentAssertions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Neza.Entity.Users;
using Neza.Infrastructure.Identity;
using Snowfake.ix;
using System.IdentityModel.Tokens.Jwt;

namespace Neza.Tests.Identity;

public sealed class IdentityTokenFactoryPlatformUserTests
{
    [Fact]
    public void Create_ShouldIncludePlatformUserIdClaim_WhenUserIsLinked()
    {
        var factory = new IdentityAccessTokenFactory(
            Options.Create(new JwtSettings
            {
                Issuer = "cephalon-tests",
                Audience = "cephalon-clients",
                Key = "cephalon-tests-signing-key-2026-abcdef",
                AccessTokenLifetimeMinutes = 30
            }),
            new TestHostEnvironment(),
            NullLogger<IdentityAccessTokenFactory>.Instance);

        var user = new User(Sfid.FromInt64(100), "tom@example.com", "Tom Tester")
        {
            tenant_id = Sfid.FromInt64(200),
            platform_user_id = Sfid.FromInt64(300),
            user_name = "tom",
            normalized_user_name = User.NormalizeKey("tom")
        };

        var token = factory.Create(user, [], []);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token.access_token);

        jwt.Claims.Should().Contain(claim => claim.Type == "platform-user-id" && claim.Value == "300");
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Neza.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
