using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Core.Infrastructures;

public partial class ReadDbContext : CephalonDbContextBase<ReadDbContext>
{
    public ReadDbContext(
        DbContextOptions<ReadDbContext> options,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null) : base(options, tenantContextAccessor, multiTenancySettings)
    {
    }

    protected ReadDbContext(
        DbContextOptions options,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null) : base(options, tenantContextAccessor, multiTenancySettings)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ThrowIfDocumentDatabaseProviderIsConfigured(nameof(ReadDbContext));
        OnModelCreatingPartial(modelBuilder);
        ApplyTenantFilters(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
