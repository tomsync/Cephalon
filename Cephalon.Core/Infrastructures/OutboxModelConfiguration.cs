using Cephalon.Core.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Core.Infrastructures;

internal static class OutboxModelConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessageEntity>(entity =>
        {
            entity.ToTable("outbox_messages");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.OccurredAt).HasColumnName("occurred_at").IsRequired();
            entity.Property(x => x.Type).HasColumnName("type").HasMaxLength(512).IsRequired();
            entity.Property(x => x.Payload).HasColumnName("payload").IsRequired();
            entity.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(256);
            entity.Property(x => x.TenantId).HasColumnName("tenant_id").HasMaxLength(128);
            entity.Property(x => x.ProcessedAt).HasColumnName("processed_at");
            entity.Property(x => x.Error).HasColumnName("error");

            entity.HasIndex(x => new { x.ProcessedAt, x.OccurredAt })
                .HasDatabaseName("ix_outbox_messages_processed_at_occurred_at");
            entity.HasIndex(x => x.CorrelationId)
                .HasDatabaseName("ix_outbox_messages_correlation_id");
        });
    }
}
