using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Neza.Infrastructure.Persistence;

public sealed class NezaHistoryDbContext : RecordHistoryDbContext
{
    public NezaHistoryDbContext(
        DbContextOptions<NezaHistoryDbContext> options,
        ITenantContextAccessor? tenantContextAccessor = null,
        IOptions<MultiTenancySettings>? multiTenancyOptions = null)
        : base(options, tenantContextAccessor, multiTenancyOptions?.Value)
    {
    }
}
