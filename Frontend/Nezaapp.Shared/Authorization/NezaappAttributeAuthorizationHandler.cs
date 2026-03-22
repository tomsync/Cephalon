using Microsoft.AspNetCore.Authorization;

namespace Nezaapp.Shared.Authorization;

public sealed class NezaappAttributeAuthorizationHandler
    : AuthorizationHandler<NezaappAttributeRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        NezaappAttributeRequirement requirement)
    {
        var claims = context.User.FindAll(requirement.AttributeName);

        var authorized = requirement.AllowedValues.Count == 0
            ? claims.Any()
            : claims.Any(claim => requirement.AllowedValues.Contains(claim.Value, StringComparer.Ordinal));

        if (authorized)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
