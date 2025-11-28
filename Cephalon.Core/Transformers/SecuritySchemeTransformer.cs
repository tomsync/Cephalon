using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
namespace Cephalon.Core.Transformers;

internal sealed class SecuritySchemeTransformer(IAuthenticationSchemeProvider authenticationSchemeProvider) : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var authenticationSchemes = await authenticationSchemeProvider.GetAllSchemesAsync();

        // Prepare security schemes to add (Bearer only when available; always add ApiKey and ClientId)
        var securitySchemes = new Dictionary<string, IOpenApiSecurityScheme>();

        if (authenticationSchemes.Any(authScheme => authScheme.Name == "Bearer"))
        {
            securitySchemes["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                In = ParameterLocation.Header,
                BearerFormat = "Json Web Token",
                Description = "JWT Bearer authentication"
            };
        }

        // API Key header
        securitySchemes["x-api-key"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            Name = "x-api-key",
            In = ParameterLocation.Header,
            Description = "API key header"
        };

        // Client Id header
        securitySchemes["x-client-id"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            Name = "x-client-id",
            In = ParameterLocation.Header,
            Description = "Client identifier header"
        };

        // Ensure components and merge/assign security schemes
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        foreach (var kv in securitySchemes)
        {
            document.Components.SecuritySchemes[kv.Key] = kv.Value;
        }

        // Apply security requirements to operations.
        // Add one OpenApiSecurityRequirement per scheme so they are treated as alternatives (OR).
        foreach (var operation in document.Paths.Values.SelectMany(p => p.Operations))
        {
            operation.Value.Security ??= new List<OpenApiSecurityRequirement>();

            foreach (var schemeName in securitySchemes.Keys)
            {
                var requirement = new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(schemeName, document)] = []
                };
                operation.Value.Security.Add(requirement);
            }
        }
    }
}