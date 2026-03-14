using Cephalon.Core.Transformers;
using FluentAssertions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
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
            var schema = document.Components.Schemas["TestClass"] as OpenApiSchema;
            schema.Should().NotBeNull();
            schema!.Description.Should().Contain("Test class summary");
            
            var property = schema.Properties["TestProperty"] as OpenApiSchema;
            property.Should().NotBeNull();
            property!.Description.Should().Contain("Test property summary");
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
            var schema = document.Components.Schemas["TestClass"] as OpenApiSchema;
            var property = schema!.Properties[schemaPropertyName] as OpenApiSchema;
            property!.Description.Should().Contain("Temperature property");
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