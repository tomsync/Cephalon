using Cephalon.Core.Models.Settings;
using FluentAssertions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Neza.Entity.Users;
using Neza.Infrastructure.Identity;
using Snowfake.ix;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Neza.Tests.Identity;

public class IdentityAccessTokenFactoryTests
{
    [Fact]
    public void Create_ShouldIncludeUserAndRoleClaims()
    {
        var factory = CreateFactory(new JwtSettings
        {
            Issuer = "cephalon-tests",
            Audience = "cephalon-clients",
            Key = "cephalon-tests-signing-key-2026-abcdef",
            AccessTokenLifetimeMinutes = 30
        });

        var user = new User(Sfid.FromInt64(100), "tom@example.com", "Tom Tester")
        {
            tenant_id = Sfid.FromInt64(200),
            user_name = "tom",
            normalized_user_name = User.NormalizeKey("tom")
        };

        var token = factory.Create(
            user,
            ["admin", "operator"],
            [
                new Claim("department", "engineering")
            ]);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token.access_token);

        jwt.Claims.Should().Contain(claim => claim.Type == JwtRegisteredClaimNames.Sub && claim.Value == user.id.ToString());
        jwt.Claims.Should().Contain(claim => claim.Type == ClaimTypes.Name && claim.Value == "tom");
        jwt.Claims.Should().Contain(claim => claim.Type == ClaimTypes.Email && claim.Value == "tom@example.com");
        jwt.Claims.Should().Contain(claim => claim.Type == ClaimTypes.Role && claim.Value == "admin");
        jwt.Claims.Should().Contain(claim => claim.Type == ClaimTypes.Role && claim.Value == "operator");
        jwt.Claims.Should().Contain(claim => claim.Type == "tenant-id" && claim.Value == user.tenant_id.ToString());
        jwt.Claims.Should().Contain(claim => claim.Type == "department" && claim.Value == "engineering");
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Local")]
    public void Create_ShouldUseDevelopmentFallbackKey_WhenKeyIsMissing(string environmentName)
    {
        var factory = CreateFactory(
            new JwtSettings
            {
                Issuer = "cephalon-tests",
                Audience = "cephalon-clients",
                AccessTokenLifetimeMinutes = 30
            },
            environmentName: environmentName);

        var user = new User(Sfid.FromInt64(101), "dev@example.com", "Dev User")
        {
            tenant_id = Sfid.FromInt64(201),
            user_name = "dev",
            normalized_user_name = User.NormalizeKey("dev")
        };

        var token = factory.Create(user, [], []);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token.access_token);

        jwt.Issuer.Should().Be("cephalon-tests");
        jwt.Audiences.Should().Contain("cephalon-clients");
    }

    [Fact]
    public void Create_ShouldThrow_WhenKeyIsMissing_OutsideDevelopment()
    {
        var factory = CreateFactory(
            new JwtSettings
            {
                Issuer = "cephalon-tests",
                Audience = "cephalon-clients"
            },
            environmentName: Environments.Staging);

        var user = new User(Sfid.FromInt64(102), "staging@example.com", "Stage User")
        {
            tenant_id = Sfid.FromInt64(202),
            user_name = "stage",
            normalized_user_name = User.NormalizeKey("stage")
        };

        var action = () => factory.Create(user, [], []);

        action.Should()
            .Throw<InvalidOperationException>()
            .WithMessage("Jwt:Key is required to issue local access tokens outside Development or Local*");
    }

    private static IdentityAccessTokenFactory CreateFactory(JwtSettings settings, string environmentName = "Development")
        => new(
            Options.Create(settings),
            new TestHostEnvironment(environmentName),
            NullLogger<IdentityAccessTokenFactory>.Instance);

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Neza.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
