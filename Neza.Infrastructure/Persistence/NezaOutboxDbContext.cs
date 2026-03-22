using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Neza.Infrastructure.Persistence;

public sealed class NezaOutboxDbContext : OutboxDbContext
{
    public NezaOutboxDbContext(
        DbContextOptions<NezaOutboxDbContext> options,
        ITenantContextAccessor? tenantContextAccessor = null,
        IOptions<MultiTenancySettings>? multiTenancyOptions = null)
        : base(options, tenantContextAccessor, multiTenancyOptions?.Value)
    {
    }
}
