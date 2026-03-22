using Cephalon.Core.Utilities;
using FluentAssertions;

namespace Cephalon.Tests.Utilities;

public class CorsOriginMatcherTests
{
    private static readonly string[] s_allowedOrigins =
    [
        "https://localhost:7114",
        "http://localhost:5063",
        "https://app.lvh.me:7114",
        "http://app.lvh.me:5063",
        "https://aa.bb.com",
        "http://www.ggg.com",
        "137.125.10.55",
        "https://*.mydomain.com:888",
        "http://*.secondm.com",
        "https://*dev*.thirdm.com:999",
        "http://fe-*.fourthm.com",
        "http://*-dev.fourthm.com",
        "https://*.dev.fifthm.com:777",
        "http://123.100.30.20"
    ];

    [Theory]
    [InlineData("https://localhost:7114")]
    [InlineData("http://localhost:5063")]
    [InlineData("https://app.lvh.me:7114")]
    [InlineData("http://app.lvh.me:5063")]
    [InlineData("https://aa.bb.com")]
    [InlineData("http://www.ggg.com")]
    [InlineData("http://137.125.10.55")]
    [InlineData("https://137.125.10.55:8443")]
    [InlineData("https://api.mydomain.com:888")]
    [InlineData("http://foo.secondm.com")]
    [InlineData("https://mydevbox.thirdm.com:999")]
    [InlineData("http://fe-app.fourthm.com")]
    [InlineData("http://web-dev.fourthm.com")]
    [InlineData("https://tenant.dev.fifthm.com:777")]
    [InlineData("http://123.100.30.20")]
    public void IsOriginAllowed_ShouldMatchSupportedConfiguredPatterns(string origin)
    {
        CorsOriginMatcher.IsOriginAllowed(origin, s_allowedOrigins).Should().BeTrue();
    }

    [Theory]
    [InlineData("https://localhost:5063")]
    [InlineData("https://app.lvh.me:5063")]
    [InlineData("http://aa.bb.com")]
    [InlineData("https://www.ggg.com")]
    [InlineData("https://api.mydomain.com:889")]
    [InlineData("https://foo.secondm.com")]
    [InlineData("http://mydevbox.thirdm.com:999")]
    [InlineData("http://fe-app.fourthm.com:9000")]
    [InlineData("https://tenant.fifthm.com:777")]
    [InlineData("https://123.100.30.20")]
    [InlineData("not-an-origin")]
    public void IsOriginAllowed_ShouldRejectOriginsOutsideConfiguredPatterns(string origin)
    {
        CorsOriginMatcher.IsOriginAllowed(origin, s_allowedOrigins).Should().BeFalse();
    }

    [Fact]
    public void IsOriginAllowed_ShouldIgnoreMalformedConfiguredPatterns()
    {
        string[] allowedOrigins =
        [
            "://bad-pattern",
            "https://valid.example.com"
        ];

        CorsOriginMatcher.IsOriginAllowed("https://valid.example.com", allowedOrigins).Should().BeTrue();
        CorsOriginMatcher.IsOriginAllowed("https://other.example.com", allowedOrigins).Should().BeFalse();
    }

    [Theory]
    [InlineData("https://localhost:7114")]
    [InlineData("http://app.lvh.me:5063")]
    [InlineData("https://tenant.example.com:9999")]
    public void IsOriginAllowed_ShouldAllowAnyValidOrigin_WhenConfiguredWithGlobalWildcard(string origin)
    {
        string[] allowedOrigins =
        [
            "*"
        ];

        CorsOriginMatcher.IsOriginAllowed(origin, allowedOrigins).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-origin")]
    public void IsOriginAllowed_ShouldRejectInvalidOrigin_WhenConfiguredWithGlobalWildcard(string origin)
    {
        string[] allowedOrigins =
        [
            "*"
        ];

        CorsOriginMatcher.IsOriginAllowed(origin, allowedOrigins).Should().BeFalse();
    }
}
