using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.OpenApi;
namespace Cephalon.Core.Transformers;

internal sealed class SecuritySchemeTransformer(IAuthenticationSchemeProvider authenticationSchemeProvider,IConfiguration configuration) : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {        
        var openApiSettings = configuration.GetSection("OpenApi").GetSection("SecuritySchemes").Get<IEnumerable<OpenApiSecurityScheme>>();
        if(openApiSettings is null || !openApiSettings.Any())
            return;

        var authenticationSchemes = await authenticationSchemeProvider.GetAllSchemesAsync();
        var securitySchemes = new Dictionary<string, IOpenApiSecurityScheme>();

        foreach (var scheme in openApiSettings.Where(x=>!string.IsNullOrEmpty(x.Name)).ToArray())
        {
            var openApiScheme = new OpenApiSecurityScheme
            {
                Type = scheme.Type,
                Name = scheme.Name,
                In = scheme.In,
                Description = scheme.Description                    
            };

            if (!string.IsNullOrEmpty(scheme.Scheme))
            {
                openApiScheme.Scheme = scheme.Scheme;
            }
            if(!string.IsNullOrEmpty(scheme.BearerFormat))
            {
                openApiScheme.BearerFormat = scheme.BearerFormat;
            }
            if (scheme.OpenIdConnectUrl is not null)
            {
                openApiScheme.OpenIdConnectUrl = scheme.OpenIdConnectUrl;
            }
            if (scheme.Flows is not null)
            {
                openApiScheme.Flows = scheme.Flows;
            }
            if(scheme.Extensions is not null)
            {
                openApiScheme.Extensions = scheme.Extensions;
            }

            securitySchemes[scheme.Name] = openApiScheme;
        }
        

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