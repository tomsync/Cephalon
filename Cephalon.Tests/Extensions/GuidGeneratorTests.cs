using Cephalon.Extensions;
using FluentAssertions;

namespace Cephalon.Tests.Extensions;

public sealed class GuidGeneratorTests
{
    [Fact]
    public void NewGuid_ShouldGenerateVersion7Guid()
    {
        var value = GuidGenerator.NewGuid();

        value.ToString("D")[14].Should().Be('7');
    }

    [Fact]
    public void NewString_ShouldRespectRequestedFormat()
    {
        var value = GuidGenerator.NewString("N");

        value.Should().HaveLength(32);
        value[12].Should().Be('7');
    }
}
