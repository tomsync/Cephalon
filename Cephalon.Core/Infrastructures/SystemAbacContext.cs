using Cephalon.Core.Interfaces;
using System.Collections.Frozen;

namespace Cephalon.Core.Infrastructures;

public sealed class SystemAbacContext : IAbacContext
{
    public static SystemAbacContext Instance { get; } = new();

    private SystemAbacContext() { }

    public string? UserId => "system";
    public string? TenantId => null;
    public bool IsAuthenticated => true;
    public bool IsSystem => true;
    public IReadOnlySet<string> Roles { get; } = FrozenSet<string>.Empty;
    public IReadOnlyDictionary<string, string[]> Attributes { get; } = FrozenDictionary<string, string[]>.Empty;

    public bool HasRole(string role) => false;

    public bool HasAttribute(string key, string? value = null) => false;
}