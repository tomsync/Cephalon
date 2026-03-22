using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Core.Infrastructures;

public class OutboxDbContext : CephalonDbContextBase<OutboxDbContext>
{
    public OutboxDbContext(
        DbContextOptions<OutboxDbContext> options,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null) : base(options, tenantContextAccessor, multiTenancySettings)
    {
    }

    protected OutboxDbContext(
        DbContextOptions options,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null) : base(options, tenantContextAccessor, multiTenancySettings)
    {
    }

    public DbSet<OutboxMessageEntity> Outbox => Set<OutboxMessageEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ThrowIfDocumentDatabaseProviderIsConfigured(nameof(OutboxDbContext));
        OutboxModelConfiguration.Configure(modelBuilder);
    }
}
