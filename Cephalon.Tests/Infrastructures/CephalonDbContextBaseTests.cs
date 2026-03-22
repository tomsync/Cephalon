using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Multitenancy;
using Cephalon.Extensions;
using Cephalon.Extensions.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Snowfake.ix;

namespace Cephalon.Tests.Infrastructures;

public sealed class CephalonDbContextBaseTests
{
    [Fact]
    public async Task QueryFilter_ShouldNotThrow_WhenTenantIsUnresolved()
    {
        var options = new DbContextOptionsBuilder<TestTenantDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .Options;

        var tenantContextAccessor = new TestTenantContextAccessor
        {
            Current = TenantContext.Unresolved(enabled: true)
        };

        await using var dbContext = new TestTenantDbContext(
            options,
            tenantContextAccessor,
            new MultiTenancySettings { Enabled = true });

        dbContext.Items.Add(new TestTenantEntity
        {
            id = GuidGenerator.NewGuid(),
            tenant_id = new Sfid(101),
            name = "first"
        });

        await dbContext.SaveChangesAsync();

        var act = async () => await dbContext.Items.AnyAsync();

        await act.Should().NotThrowAsync();
        (await act()).Should().BeTrue();
    }

    [Fact]
    public async Task QueryFilter_ShouldRestrictResults_ToResolvedTenant()
    {
        var options = new DbContextOptionsBuilder<TestTenantDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .Options;

        var tenantContextAccessor = new TestTenantContextAccessor
        {
            Current = new TenantContext(
                enabled: true,
                resolved: true,
                tenant_id: new Sfid(101),
                slug: "acme",
                normalized_slug: "ACME",
                display_name: "Acme",
                owner_user_id: null,
                matched_host: "acme.lvh.me",
                is_system_owned_domain: false,
                deployment_mode: TenantDeploymentMode.SharedDatabase,
                database_routes: new Dictionary<string, TenantDatabaseRoute>(StringComparer.OrdinalIgnoreCase))
        };

        await using var dbContext = new TestTenantDbContext(
            options,
            tenantContextAccessor,
            new MultiTenancySettings { Enabled = true });

        dbContext.Items.AddRange(
            new TestTenantEntity
            {
                id = GuidGenerator.NewGuid(),
                tenant_id = new Sfid(101),
                name = "visible"
            },
            new TestTenantEntity
            {
                id = GuidGenerator.NewGuid(),
                tenant_id = new Sfid(202),
                name = "hidden"
            });

        await dbContext.SaveChangesAsync();

        var items = await dbContext.Items
            .OrderBy(x => x.name)
            .Select(x => x.name)
            .ToListAsync();

        items.Should().Equal("visible");
    }

    private sealed class TestTenantDbContext : CephalonDbContextBase<TestTenantDbContext>
    {
        public TestTenantDbContext(
            DbContextOptions options,
            ITenantContextAccessor? tenantContextAccessor = null,
            MultiTenancySettings? multiTenancySettings = null)
            : base(options, tenantContextAccessor, multiTenancySettings)
        {
        }

        public DbSet<TestTenantEntity> Items => Set<TestTenantEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<TestTenantEntity>(entity =>
            {
                entity.ToTable("tenant_items");
                entity.HasKey(x => x.id);
                entity.Property(x => x.id).HasColumnName("id");
                entity.Property(x => x.name).HasColumnName("name").HasMaxLength(200).IsRequired();
                ConfigureTenantOwnedEntity(entity);
            });

            ApplyTenantFilters(modelBuilder);
        }
    }

    private sealed class TestTenantEntity : ITenantOwnedEntity
    {
        public Guid id { get; set; }
        public Sfid tenant_id { get; set; }
        public string name { get; set; } = string.Empty;
    }

    private sealed class TestTenantContextAccessor : ITenantContextAccessor
    {
        public TenantContext Current { get; set; } = TenantContext.Disabled;

        public IDisposable Use(TenantContext tenantContext)
        {
            var previous = Current;
            Current = tenantContext;
            return new RestoreScope(this, previous);
        }

        private sealed class RestoreScope(TestTenantContextAccessor accessor, TenantContext previous) : IDisposable
        {
            public void Dispose()
            {
                accessor.Current = previous;
            }
        }
    }
}
