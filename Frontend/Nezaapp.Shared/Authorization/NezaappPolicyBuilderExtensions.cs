using Microsoft.AspNetCore.Authorization;

namespace Nezaapp.Shared.Authorization;

public static class NezaappPolicyBuilderExtensions
{
    public static AuthorizationPolicyBuilder RequireAttribute(
        this AuthorizationPolicyBuilder builder,
        string attributeName,
        params string[] allowedValues)
    {
        builder.AddRequirements(new NezaappAttributeRequirement(attributeName, allowedValues));
        return builder;
    }
}
