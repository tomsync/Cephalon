using Microsoft.AspNetCore.Authorization;

namespace Nezaapp.Shared.Authorization;

public sealed class NezaappAttributeRequirement : IAuthorizationRequirement
{
    public NezaappAttributeRequirement(string attributeName, params string[] allowedValues)
    {
        AttributeName = attributeName;
        AllowedValues = allowedValues
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToArray();
    }

    public string AttributeName { get; }
    public IReadOnlyList<string> AllowedValues { get; }
}
