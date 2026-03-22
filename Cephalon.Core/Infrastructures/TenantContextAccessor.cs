using Cephalon.Core.Interfaces;
using Cephalon.Core.Multitenancy;

namespace Cephalon.Core.Infrastructures;

public sealed class TenantContextAccessor : ITenantContextAccessor
{
    private static readonly AsyncLocal<TenantContextHolder?> s_current = new();

    public TenantContext Current
    {
        get => s_current.Value?.TenantContext ?? TenantContext.Disabled;
        set => s_current.Value = new TenantContextHolder(value);
    }

    public IDisposable Use(TenantContext tenantContext)
    {
        var previous = Current;
        Current = tenantContext;
        return new RestoreScope(this, previous);
    }

    private sealed class RestoreScope(TenantContextAccessor accessor, TenantContext previous) : IDisposable
    {
        public void Dispose()
        {
            accessor.Current = previous;
        }
    }

    private sealed record TenantContextHolder(TenantContext TenantContext);
}
