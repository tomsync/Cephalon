namespace Cephalon.Core.Interfaces;

public interface IAbacContext
{
    string? UserId { get; }
    string? TenantId { get; }
    bool IsAuthenticated { get; }
    bool IsSystem { get; }
    IReadOnlySet<string> Roles { get; }
    IReadOnlyDictionary<string, string[]> Attributes { get; }
    bool HasRole(string role);
    bool HasAttribute(string key, string? value = null);
}