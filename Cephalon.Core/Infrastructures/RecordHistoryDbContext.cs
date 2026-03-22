using Cephalon.Core.Contracts;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MongoDB.EntityFrameworkCore.Extensions;

namespace Cephalon.Core.Infrastructures;

public class RecordHistoryDbContext : CephalonDbContextBase<RecordHistoryDbContext>
{
    public RecordHistoryDbContext(
        DbContextOptions<RecordHistoryDbContext> options,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null)
        : base(options, tenantContextAccessor, multiTenancySettings)
    {
    }

    protected RecordHistoryDbContext(
        DbContextOptions options,
        ITenantContextAccessor? tenantContextAccessor = null,
        MultiTenancySettings? multiTenancySettings = null)
        : base(options, tenantContextAccessor, multiTenancySettings)
    {
    }

    public DbSet<RecordHistoryEntity> RecordHistory => Set<RecordHistoryEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var entity = modelBuilder.Entity<RecordHistoryEntity>();
        ConfigureCommonEntity(entity);

        if (is_cosmos_db)
        {
            entity.HasKey(x => x.id);
            entity.ToContainer("record_history");
            entity.HasPartitionKey(x => x.partition_key);
            return;
        }

        if (is_mongo_db)
        {
            entity.HasKey(x => x.id);
            entity.ToCollection("record_history");
            return;
        }

        entity.HasKey(x => new { x.occurred_at, x.id });
        entity.ToTable("record_history");
        entity.Property(x => x.id).HasColumnName("id");
        entity.Property(x => x.occurred_at).HasColumnName("occurred_at");
        entity.Property(x => x.action).HasColumnName("action");
        entity.Property(x => x.entity_name).HasColumnName("entity_name");
        entity.Property(x => x.entity_type).HasColumnName("entity_type");
        entity.Property(x => x.object_name).HasColumnName("object_name");
        entity.Property(x => x.record_key).HasColumnName("record_key");
        entity.Property(x => x.partition_key).HasColumnName("partition_key");
        entity.Property(x => x.tenant_id).HasColumnName("tenant_id");
        entity.Property(x => x.actor_id).HasColumnName("actor_id");
        entity.Property(x => x.correlation_id).HasColumnName("correlation_id");
        entity.Property(x => x.before_json).HasColumnName("before_json");
        entity.Property(x => x.after_json).HasColumnName("after_json");
        entity.Property(x => x.changed_columns_json).HasColumnName("changed_columns_json");

        entity.HasIndex(x => x.id)
            .HasDatabaseName("ix_record_history_id");
        entity.HasIndex(x => new { x.partition_key, x.entity_type, x.record_key, x.occurred_at, x.id })
            .HasDatabaseName("ix_record_history_partition_entity_record_occurred_at_id");
        entity.HasIndex(x => x.correlation_id)
            .HasDatabaseName("ix_record_history_correlation_id");
    }

    private static void ConfigureCommonEntity(EntityTypeBuilder<RecordHistoryEntity> entity)
    {
        entity.Property(x => x.occurred_at).IsRequired();
        entity.Property(x => x.action).HasMaxLength(32).IsRequired();
        entity.Property(x => x.entity_name).HasMaxLength(256).IsRequired();
        entity.Property(x => x.entity_type).HasMaxLength(1024).IsRequired();
        entity.Property(x => x.object_name).HasMaxLength(256).IsRequired();
        entity.Property(x => x.record_key).HasMaxLength(2048).IsRequired();
        entity.Property(x => x.partition_key).HasMaxLength(2048).IsRequired();
        entity.Property(x => x.tenant_id).HasMaxLength(256);
        entity.Property(x => x.actor_id).HasMaxLength(256);
        entity.Property(x => x.correlation_id).HasMaxLength(256);
    }
}
