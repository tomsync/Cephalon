using Cephalon.Core.Interfaces;
using Microsoft.AspNetCore.Http;
using System.Collections.Frozen;
using System.Security.Claims;

namespace Cephalon.Core.Infrastructures;

public sealed class HttpAbacContext : IAbacContext
{
    private readonly FrozenSet<string> _roles;
    private readonly FrozenDictionary<string, string[]> _attributes;

    public HttpAbacContext(IHttpContextAccessor accessor, ITenantContextAccessor? tenantContextAccessor = null)
    {
        var user = accessor.HttpContext?.User;
        var tenantContext = tenantContextAccessor?.Current;
        IsAuthenticated = user?.Identity?.IsAuthenticated == true;
        UserId = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user?.FindFirst("sub")?.Value;
        TenantId = user?.FindFirst("tenant-id")?.Value
            ?? user?.FindFirst("tenant")?.Value
            ?? tenantContext?.tenant_id?.ToString();

        var claims = user?.Claims ?? Enumerable.Empty<Claim>();

        _roles = claims
            .Where(c => c.Type is ClaimTypes.Role or "role")
            .Select(c => c.Value)
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

        _attributes = claims
            .GroupBy(c => c.Type, StringComparer.Ordinal)
            .ToFrozenDictionary(
                g => g.Key,
                g => g.Select(c => c.Value).Distinct(StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);
    }

    public string? UserId { get; }
    public string? TenantId { get; }
    public bool IsAuthenticated { get; }
    public bool IsSystem => false;
    public IReadOnlySet<string> Roles => _roles;
    public IReadOnlyDictionary<string, string[]> Attributes => _attributes;

    public bool HasRole(string role) => _roles.Contains(role);

    public bool HasAttribute(string key, string? value = null)
    {
        if (!_attributes.TryGetValue(key, out var values))
            return false;

        return value is null || Array.Exists(values, v => StringComparer.Ordinal.Equals(v, value));
    }
}
