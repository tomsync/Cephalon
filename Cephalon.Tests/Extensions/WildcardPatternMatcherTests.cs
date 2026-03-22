using Cephalon.Extensions;
using Cephalon.Extensions.Utilities;
using FluentAssertions;

namespace Cephalon.Tests.Extensions;

public class WildcardPatternMatcherTests
{
    [Theory]
    [InlineData("/health/live", "/health/*")]
    [InlineData("/assets/logo.png", "/*.png")]
    [InlineData("Sample.Module", "Sample.*")]
    [InlineData("Sample.Module", "*Module")]
    [InlineData("/api/v1/users", "/api/")]
    public void IsMatch_ShouldSupportWildcardAndPrefixPatterns(string input, string pattern)
    {
        WildcardPatternMatcher.IsMatch(input, pattern).Should().BeTrue();
    }

    [Fact]
    public void IsIncludedPaths_ShouldUseWildcardMatcherForCollectionChecks()
    {
        "/api/v1/users".IsIncludedPaths(["/health/*", "/api/"]).Should().BeTrue();
    }

    [Fact]
    public void IsAnyMatch_ShouldReturnFalse_WhenNoPatternMatches()
    {
        WildcardPatternMatcher.IsAnyMatch("Cephalon.Core", ["Sample.*", "Other.*"]).Should().BeFalse();
    }
}
