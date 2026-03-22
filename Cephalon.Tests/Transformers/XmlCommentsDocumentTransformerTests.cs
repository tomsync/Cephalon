using Cephalon.Core.Transformers;
using FluentAssertions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Net.Http;
using Xunit;

namespace Cephalon.Core.Tests.Transformers;

public class XmlCommentsDocumentTransformerTests
{
    [Fact]
    public async Task TransformAsync_WithNoMembers_ShouldNotModifyDocument()
    {
        // Arrange
        var transformer = new XmlCommentsDocumentTransformer([]);
        var document = new OpenApiDocument();
        var context = CreateContext();

        // Act
        await transformer.TransformAsync(document, context, CancellationToken.None);

        // Assert
        document.Components.Should().BeNull();
    }

    [Fact]
    public async Task TransformAsync_WithSchemas_ShouldAddDescriptions()
    {
        // Arrange
        var xmlContent = """
            <?xml version="1.0"?>
            <doc>
                <members>
                    <member name="T:TestNamespace.TestClass">
                        <summary>Test class summary</summary>
                    </member>
                    <member name="P:TestNamespace.TestClass.TestProperty">
                        <summary>Test property summary</summary>
                    </member>
                </members>
            </doc>
            """;
        
        var xmlPath = Path.GetTempFileName();
        await File.WriteAllTextAsync(xmlPath, xmlContent);
        
        try
        {
            var transformer = new XmlCommentsDocumentTransformer([xmlPath]);
            var document = CreateDocumentWithSchema("TestClass", "TestProperty");
            var context = CreateContext();

            // Act
            await transformer.TransformAsync(document, context, CancellationToken.None);

            // Assert
            var components = document.Components;
            components.Should().NotBeNull();

            var schemas = components!.Schemas;
            schemas.Should().NotBeNull();

            var schema = schemas!["TestClass"] as OpenApiSchema;
            schema.Should().NotBeNull();
            var schemaDescription = schema!.Description;
            schemaDescription.Should().Contain("Test class summary");
            
            var properties = schema.Properties;
            properties.Should().NotBeNull();

            var property = properties!["TestProperty"] as OpenApiSchema;
            property.Should().NotBeNull();
            var propertyDescription = property!.Description;
            propertyDescription.Should().Contain("Test property summary");
        }
        finally
        {
            File.Delete(xmlPath);
        }
    }

    [Theory]
    [InlineData("temperatureC", "TemperatureC")]
    [InlineData("TemperatureC", "temperatureC")]
    public async Task TransformAsync_ShouldHandleCamelPascalCaseConversion(string xmlPropertyName, string schemaPropertyName)
    {
        // Arrange
        var xmlContent = $"""
            <?xml version="1.0"?>
            <doc>
                <members>
                    <member name="P:TestNamespace.TestClass.{xmlPropertyName}">
                        <summary>Temperature property</summary>
                    </member>
                </members>
            </doc>
            """;
        
        var xmlPath = Path.GetTempFileName();
        await File.WriteAllTextAsync(xmlPath, xmlContent);
        
        try
        {
            var transformer = new XmlCommentsDocumentTransformer([xmlPath]);
            var document = CreateDocumentWithSchema("TestClass", schemaPropertyName);
            var context = CreateContext();

            // Act
            await transformer.TransformAsync(document, context, CancellationToken.None);

            // Assert
            var components = document.Components;
            components.Should().NotBeNull();

            var schemas = components!.Schemas;
            schemas.Should().NotBeNull();

            var schema = schemas!["TestClass"] as OpenApiSchema;
            schema.Should().NotBeNull();

            var properties = schema!.Properties;
            properties.Should().NotBeNull();

            var property = properties![schemaPropertyName] as OpenApiSchema;
            property.Should().NotBeNull();

            var propertyDescription = property!.Description;
            propertyDescription.Should().Contain("Temperature property");
        }
        finally
        {
            File.Delete(xmlPath);
        }
    }

    [Fact]
    public async Task TransformAsync_WithVersionedMinimalApiOperationId_ShouldApplyMethodComments()
    {
        var xmlContent = """
            <?xml version="1.0"?>
            <doc>
                <members>
                    <member name="M:TestNamespace.UsersEndpoints.CreateAsync(TestNamespace.CreateUserRequest)">
                        <summary>Create a user.</summary>
                        <returns>The created user.</returns>
                    </member>
                </members>
            </doc>
            """;

        var xmlPath = Path.GetTempFileName();
        await File.WriteAllTextAsync(xmlPath, xmlContent);

        try
        {
            var transformer = new XmlCommentsDocumentTransformer([xmlPath]);
            var document = new OpenApiDocument
            {
                Paths =
                {
                    ["/api/v1/users"] = new OpenApiPathItem
                    {
                        Operations = new Dictionary<HttpMethod, OpenApiOperation>
                        {
                            [HttpMethod.Post] = new OpenApiOperation
                            {
                                OperationId = "Users_Create_V1",
                                Responses = new OpenApiResponses()
                            }
                        }
                    }
                }
            };

            await transformer.TransformAsync(document, CreateContext(), CancellationToken.None);

            var paths = document.Paths;
            paths.Should().NotBeNull();

            var path = paths!["/api/v1/users"];
            var operations = path.Operations;
            operations.Should().NotBeNull();

            var operation = operations![HttpMethod.Post];
            operation.Summary.Should().Be("Create a user.");
            operation.Description.Should().NotBeNull();
            operation.Description!.Should().Contain("Create a user.");
            operation.Description.Should().Contain("The created user.");
        }
        finally
        {
            File.Delete(xmlPath);
        }
    }

    [Fact]
    public async Task TransformAsync_ShouldNotMatchMethodComments_WhenOnlyTagOrNamespaceMatches()
    {
        var xmlContent = """
            <?xml version="1.0"?>
            <doc>
                <members>
                    <member name="M:TestNamespace.Identity.IdentityEndpoints.BootstrapAdminAsync(TestNamespace.BootstrapAdminRequest)">
                        <summary>Bootstrap admin account for the current system.</summary>
                    </member>
                </members>
            </doc>
            """;

        var xmlPath = Path.GetTempFileName();
        await File.WriteAllTextAsync(xmlPath, xmlContent);

        try
        {
            var transformer = new XmlCommentsDocumentTransformer([xmlPath]);
            var document = new OpenApiDocument
            {
                Paths =
                {
                    ["/api/v1/identity/me"] = new OpenApiPathItem
                    {
                        Operations = new Dictionary<HttpMethod, OpenApiOperation>
                        {
                            [HttpMethod.Get] = new OpenApiOperation
                            {
                                OperationId = "Identity_Me_V1",
                                Responses = new OpenApiResponses()
                            }
                        }
                    }
                }
            };

            await transformer.TransformAsync(document, CreateContext(), CancellationToken.None);

            var operation = document.Paths!["/api/v1/identity/me"].Operations![HttpMethod.Get];
            operation.Summary.Should().BeNull();
            operation.Description.Should().BeNull();
        }
        finally
        {
            File.Delete(xmlPath);
        }
    }

    private static OpenApiDocument CreateDocumentWithSchema(string schemaName, string propertyName)
    {
        return new OpenApiDocument
        {
            Components = new OpenApiComponents
            {
                Schemas = new Dictionary<string, IOpenApiSchema>
                {
                    [schemaName] = new OpenApiSchema
                    {
                        Type = JsonSchemaType.Object,
                        Properties = new Dictionary<string, IOpenApiSchema>
                        {
                            [propertyName] = new OpenApiSchema
                            {
                                Type = JsonSchemaType.String
                            }
                        }
                    }
                }
            }
        };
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
}
