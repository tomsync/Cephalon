using Cephalon.Core.Transformers;
using FluentAssertions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Net.Http;
using System.Text.Json.Nodes;

namespace Cephalon.Core.Tests.Transformers;

public class ResultModelDocumentTransformerTests
{
    [Fact]
    public async Task TransformAsync_WithInlineSuccessResultModelSchema_ShouldRemoveErrorsFromSuccessSchema()
    {
        var document = CreateDocument();
        var transformer = new ResultModelDocumentTransformer();

        await transformer.TransformAsync(document, CreateContext(), CancellationToken.None);

        var serializedDocument = SerializeDocument(document);
        var responseSchema = serializedDocument["paths"]!["/api/v1/users"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!;
        responseSchema["$ref"]!.GetValue<string>().Should().Be("#/components/schemas/ResultModel<UserResponse>");
        serializedDocument["paths"]!["/api/v1/users"]!["get"]!["responses"]!["200"]!["description"]!
            .GetValue<string>()
            .Should()
            .Contain("#version-1/model/UserResponse");

        var successSchema = ResolveSerializedSchema(
            responseSchema,
            serializedDocument);
        successSchema["properties"]!.AsObject().Select(property => property.Key).Should().NotContain("errors");
        successSchema["title"]!.GetValue<string>().Should().Be("UserResponse");

        var originalSchema = serializedDocument["components"]!["schemas"]!["ResultModelOfUserResponse"]!;
        originalSchema["properties"]!.AsObject().Select(property => property.Key).Should().Contain("errors");

        var errorResponseSchema = serializedDocument["paths"]!["/api/v1/users"]!["get"]!["responses"]!["400"]!["content"]!["application/json"]!["schema"]!;
        errorResponseSchema["$ref"]!.GetValue<string>().Should().Be("#/components/schemas/ResultModelOfObject");
    }

    [Fact]
    public async Task TransformAsync_WithDirectSuccessSchema_ShouldApplyReadableModelTitle()
    {
        var document = CreateDirectResponseDocument();
        var transformer = new ResultModelDocumentTransformer();

        await transformer.TransformAsync(document, CreateContext(), CancellationToken.None);

        var serializedDocument = SerializeDocument(document);
        var responseSchema = serializedDocument["paths"]!["/api/v1/users/{id}"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!;
        responseSchema["$ref"]!.GetValue<string>().Should().Be("#/components/schemas/UserResponse");
        serializedDocument["paths"]!["/api/v1/users/{id}"]!["get"]!["responses"]!["200"]!["description"]!
            .GetValue<string>()
            .Should()
            .Contain("#version-1/model/UserResponse");

        var userSchema = serializedDocument["components"]!["schemas"]!["UserResponse"]!;

        userSchema["title"]!.GetValue<string>().Should().Be("UserResponse");
    }

    [Fact]
    public async Task TransformAsync_WithNullableReferencedPayload_ShouldUseReferencedModelName()
    {
        var document = CreateNullableReferencedPayloadDocument();
        var transformer = new ResultModelDocumentTransformer();

        await transformer.TransformAsync(document, CreateContext(), CancellationToken.None);

        var serializedDocument = SerializeDocument(document);
        var responseSchema = serializedDocument["paths"]!["/api/v1/identity/me"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!;
        responseSchema["$ref"]!.GetValue<string>().Should().Be("#/components/schemas/ResultModel<IdentityUserResponse>");
        serializedDocument["paths"]!["/api/v1/identity/me"]!["get"]!["responses"]!["200"]!["description"]!
            .GetValue<string>()
            .Should()
            .Contain("#version-1/model/IdentityUserResponse");

        var successSchema = ResolveSerializedSchema(responseSchema, serializedDocument);
        successSchema["title"]!.GetValue<string>().Should().Be("IdentityUserResponse");
    }

    [Fact]
    public async Task TransformAsync_WithNullableArrayPayload_ShouldUseItemModelName()
    {
        var document = CreateNullableArrayPayloadDocument();
        var transformer = new ResultModelDocumentTransformer();

        await transformer.TransformAsync(document, CreateContext(), CancellationToken.None);

        var serializedDocument = SerializeDocument(document);
        var responseSchema = serializedDocument["paths"]!["/api/v1/users"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!;
        responseSchema["$ref"]!.GetValue<string>().Should().Be("#/components/schemas/ResultModel<UserResponse[]>");
        serializedDocument["paths"]!["/api/v1/users"]!["get"]!["responses"]!["200"]!["description"]!
            .GetValue<string>()
            .Should()
            .Contain("#version-1/model/UserResponse");

        var successSchema = ResolveSerializedSchema(responseSchema, serializedDocument);
        successSchema["title"]!.GetValue<string>().Should().Be("UserResponse[]");
    }

    private static OpenApiDocument CreateDocument()
    {
        var document = new OpenApiDocument
        {
            Components = new OpenApiComponents
            {
                Schemas = new Dictionary<string, IOpenApiSchema>(),
                Responses = new Dictionary<string, IOpenApiResponse>()
            },
            Paths = []
        };

        document.Components.Schemas["UserResponse"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["id"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };

        document.Components.Schemas["Error"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["key"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };

        document.Components.Schemas["ResultModelOfUserResponse"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["data"] = new OpenApiSchemaReference("UserResponse", document),
                ["status_code"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["errors"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchemaReference("Error", document)
                }
            }
        };

        document.Components.Schemas["ResultModelOfObject"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["data"] = new OpenApiSchema { Type = JsonSchemaType.Object },
                ["status_code"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["errors"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchemaReference("Error", document)
                }
            }
        };
        document.Paths["/api/v1/users"] = new OpenApiPathItem
        {
            Operations = new Dictionary<HttpMethod, OpenApiOperation>
            {
                [HttpMethod.Get] = new OpenApiOperation
                {
                    Responses = new OpenApiResponses
                    {
                        ["200"] = new OpenApiResponse
                        {
                            Content = new Dictionary<string, OpenApiMediaType>
                            {
                                ["application/json"] = new OpenApiMediaType
                                {
                                    Schema = new OpenApiSchema
                                    {
                                        Type = JsonSchemaType.Object,
                                        Properties = new Dictionary<string, IOpenApiSchema>
                                        {
                                            ["data"] = new OpenApiSchemaReference("UserResponse", document),
                                            ["status_code"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                                            ["errors"] = new OpenApiSchema
                                            {
                                                Type = JsonSchemaType.Array,
                                                Items = new OpenApiSchemaReference("Error", document)
                                            }
                                        }
                                    }
                                }
                            }
                        },
                        ["400"] = new OpenApiResponse
                        {
                            Content = new Dictionary<string, OpenApiMediaType>
                            {
                                ["application/json"] = new OpenApiMediaType
                                {
                                    Schema = new OpenApiSchemaReference("ResultModelOfObject", document)
                                }
                            }
                        }
                    }
                }
            }
        };

        return document;
    }

    private static OpenApiDocument CreateDirectResponseDocument()
    {
        var document = new OpenApiDocument
        {
            Components = new OpenApiComponents
            {
                Schemas = new Dictionary<string, IOpenApiSchema>(),
                Responses = new Dictionary<string, IOpenApiResponse>()
            },
            Paths = []
        };

        document.Components.Schemas["UserResponse"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["id"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };

        document.Paths["/api/v1/users/{id}"] = new OpenApiPathItem
        {
            Operations = new Dictionary<HttpMethod, OpenApiOperation>
            {
                [HttpMethod.Get] = new OpenApiOperation
                {
                    Responses = new OpenApiResponses
                    {
                        ["200"] = new OpenApiResponse
                        {
                            Content = new Dictionary<string, OpenApiMediaType>
                            {
                                ["application/json"] = new OpenApiMediaType
                                {
                                    Schema = new OpenApiSchemaReference("UserResponse", document)
                                }
                            }
                        }
                    }
                }
            }
        };

        return document;
    }

    private static OpenApiDocument CreateNullableReferencedPayloadDocument()
    {
        var document = new OpenApiDocument
        {
            Components = new OpenApiComponents
            {
                Schemas = new Dictionary<string, IOpenApiSchema>(),
                Responses = new Dictionary<string, IOpenApiResponse>()
            },
            Paths = []
        };

        document.Components.Schemas["IdentityUserResponse"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["id"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };

        document.Components.Schemas["Error"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["key"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };

        document.Components.Schemas["ResultModelOfIdentityUserResponse"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["data"] = new OpenApiSchema
                {
                    OneOf =
                    [
                        new OpenApiSchema { Type = JsonSchemaType.Null },
                        new OpenApiSchemaReference("IdentityUserResponse", document)
                    ]
                },
                ["status_code"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["errors"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchemaReference("Error", document)
                }
            }
        };

        document.Paths["/api/v1/identity/me"] = new OpenApiPathItem
        {
            Operations = new Dictionary<HttpMethod, OpenApiOperation>
            {
                [HttpMethod.Get] = new OpenApiOperation
                {
                    Responses = new OpenApiResponses
                    {
                        ["200"] = new OpenApiResponse
                        {
                            Content = new Dictionary<string, OpenApiMediaType>
                            {
                                ["application/json"] = new OpenApiMediaType
                                {
                                    Schema = new OpenApiSchemaReference("ResultModelOfIdentityUserResponse", document)
                                }
                            }
                        }
                    }
                }
            }
        };

        return document;
    }

    private static OpenApiDocument CreateNullableArrayPayloadDocument()
    {
        var document = new OpenApiDocument
        {
            Components = new OpenApiComponents
            {
                Schemas = new Dictionary<string, IOpenApiSchema>(),
                Responses = new Dictionary<string, IOpenApiResponse>()
            },
            Paths = []
        };

        document.Components.Schemas["UserResponse"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["id"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };

        document.Components.Schemas["Error"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["key"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };

        document.Components.Schemas["ResultModelOfIReadOnlyListOfUserResponse"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["data"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Null | JsonSchemaType.Array,
                    Items = new OpenApiSchemaReference("UserResponse", document)
                },
                ["status_code"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["errors"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchemaReference("Error", document)
                }
            }
        };

        document.Paths["/api/v1/users"] = new OpenApiPathItem
        {
            Operations = new Dictionary<HttpMethod, OpenApiOperation>
            {
                [HttpMethod.Get] = new OpenApiOperation
                {
                    Responses = new OpenApiResponses
                    {
                        ["200"] = new OpenApiResponse
                        {
                            Content = new Dictionary<string, OpenApiMediaType>
                            {
                                ["application/json"] = new OpenApiMediaType
                                {
                                    Schema = new OpenApiSchemaReference("ResultModelOfIReadOnlyListOfUserResponse", document)
                                }
                            }
                        }
                    }
                }
            }
        };

        return document;
    }

    private static OpenApiDocumentTransformerContext CreateContext()
    {
        return new OpenApiDocumentTransformerContext
        {
            ApplicationServices = null!,
            DocumentName = "v1",
            DescriptionGroups = []
        };
    }

    private static JsonObject SerializeDocument(OpenApiDocument document)
    {
        using var stream = new MemoryStream();
        using var streamWriter = new StreamWriter(stream);
        var writer = new OpenApiJsonWriter(streamWriter);

        document.SerializeAsV3(writer);
        streamWriter.Flush();
        stream.Position = 0;

        using var streamReader = new StreamReader(stream);
        return JsonNode.Parse(streamReader.ReadToEnd())!.AsObject();
    }

    private static JsonNode ResolveSerializedSchema(JsonNode? schemaNode, JsonObject document)
    {
        schemaNode.Should().NotBeNull();

        var reference = schemaNode!["$ref"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(reference))
            return schemaNode;

        var schemaName = reference.Split('/').Last();
        return document["components"]!["schemas"]![schemaName]!;
    }
}
