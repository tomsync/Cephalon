using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cephalon.Extensions;
using FluentAssertions;

namespace Cephalon.Tests.Extensions;

public sealed class AttributeExtensionsTests
{
    [Fact]
    public void ExcludedToSubmit_should_remove_excluded_properties_from_nested_object_graph()
    {
        var payload = new SubmitEnvelope
        {
            request_id = "req_001",
            secret = "hidden",
            profile = new SubmitProfile
            {
                display_name = "Tom",
                internal_note = "do-not-send"
            }
        };

        var node = AttributeExtensions.ExcludedToSubmit(payload);

        node.Should().BeOfType<JsonObject>();
        var json = node!.ToJsonString();

        json.Should().Contain("\"request_id\"");
        json.Should().Contain("\"display_name\"");
        json.Should().NotContain("\"secret\"");
        json.Should().NotContain("\"internal_note\"");
    }

    [Fact]
    public void ExcludedToSubmit_should_support_field_and_primary_constructor_parameter_attributes()
    {
        var payload = new SubmitRecord(
            user_name: "tom",
            access_token: "secret-token",
            profile: new SubmitProfileWithFieldAttribute
            {
                visible_code = "A1",
                temp_code = "exclude-me"
            });

        var node = AttributeExtensions.ExcludedToSubmit(payload);
        var json = node!.ToJsonString();

        json.Should().Contain("\"user_name\"");
        json.Should().Contain("\"visible_code\"");
        json.Should().NotContain("\"access_token\"");
        json.Should().NotContain("\"temp_code\"");
    }

    [Fact]
    public async Task ExcludedToSubmit_should_create_http_content_without_excluded_members()
    {
        var payload = new SubmitEnvelope
        {
            request_id = "req_002",
            secret = "hidden",
            profile = new SubmitProfile
            {
                display_name = "Jane",
                internal_note = "do-not-send"
            }
        };
        var mediaType = MediaTypeHeaderValue.Parse("application/json; charset=utf-8");

        using var content = AttributeExtensions.ExcludedToSubmit(
            payload,
            new JsonSerializerOptions(JsonSerializerDefaults.Web),
            mediaType);

        var json = await content.ReadAsStringAsync();

        content.Headers.ContentType!.MediaType.Should().Be("application/json");
        json.Should().Contain("\"request_id\"");
        json.Should().NotContain("\"secret\"");
        json.Should().NotContain("\"internal_note\"");
    }

    private sealed class SubmitEnvelope
    {
        public string request_id { get; set; } = string.Empty;

        [ExcludeSubmit]
        public string secret { get; set; } = string.Empty;

        public SubmitProfile profile { get; set; } = new();
    }

    private sealed class SubmitProfile
    {
        public string display_name { get; set; } = string.Empty;

        [ExcludeSubmit]
        public string internal_note { get; set; } = string.Empty;
    }

    private sealed class SubmitProfileWithFieldAttribute
    {
        public string visible_code { get; set; } = string.Empty;

        [field: ExcludeSubmit]
        public string temp_code { get; set; } = string.Empty;
    }

    private sealed record SubmitRecord(
        string user_name,
        [param: ExcludeSubmit] string access_token,
        SubmitProfileWithFieldAttribute profile);
}
