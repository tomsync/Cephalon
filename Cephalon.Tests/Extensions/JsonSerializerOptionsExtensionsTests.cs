using Cephalon.Extensions.Converters;
using Cephalon.Extensions.Extensions;
using FluentAssertions;
using System.Text.Json;

namespace Cephalon.Tests.Extensions;

public class JsonSerializerOptionsExtensionsTests
{
    [Fact]
    public void AddCephalonDefaults_ShouldApplySerializerDefaults_AndRegisterConvertersOnlyOnce()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = false
        };

        options.AddCephalonDefaults();
        options.AddCephalonDefaults();

        options.PropertyNamingPolicy.Should().BeNull();
        options.DictionaryKeyPolicy.Should().BeNull();
        options.PropertyNameCaseInsensitive.Should().BeTrue();
        options.Converters.OfType<TrimmingStringJsonConverter>().Should().ContainSingle();
    }

    [Fact]
    public void AddCephalonDefaults_ShouldTrimIncomingStringPayloads()
    {
        var options = new JsonSerializerOptions()
            .AddCephalonDefaults();

        var payload = JsonSerializer.Deserialize<TestPayload>(
            """
            {
              "display_name": "  Alice  "
            }
            """,
            options);

        payload.Should().NotBeNull();
        payload!.display_name.Should().Be("Alice");
    }

    private sealed class TestPayload
    {
        public string? display_name { get; set; }
    }
}
