using Cephalon.Core.Multitenancy;

namespace Cephalon.Core.Interfaces;

public interface ITenantContextAccessor
{
    TenantContext Current { get; set; }
    IDisposable Use(TenantContext tenantContext);
}
