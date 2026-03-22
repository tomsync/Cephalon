using Microsoft.EntityFrameworkCore;
using Neza.Entity.Users;
using Snowfake.ef;

namespace Cephalon.Core.Infrastructures;

public partial class ReadDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.user_name).HasColumnName("user_name").HasMaxLength(256).IsRequired();
            entity.Property(x => x.normalized_user_name).HasColumnName("normalized_user_name").HasMaxLength(256).IsRequired();
            entity.Property(x => x.email).HasColumnName("email").HasMaxLength(320).IsRequired();
            entity.Property(x => x.normalized_email).HasColumnName("normalized_email").HasMaxLength(320).IsRequired();
            entity.Property(x => x.email_confirmed).HasColumnName("email_confirmed");
            entity.Property(x => x.password_hash).HasColumnName("password_hash");
            entity.Property(x => x.security_stamp).HasColumnName("security_stamp").HasMaxLength(256).IsRequired();
            entity.Property(x => x.concurrency_stamp).HasColumnName("concurrency_stamp").HasMaxLength(256).IsConcurrencyToken();
            entity.Property(x => x.phone_number).HasColumnName("phone_number").HasMaxLength(32);
            entity.Property(x => x.phone_number_confirmed).HasColumnName("phone_number_confirmed");
            entity.Property(x => x.two_factor_enabled).HasColumnName("two_factor_enabled");
            entity.Property(x => x.lockout_end).HasColumnName("lockout_end");
            entity.Property(x => x.lockout_enabled).HasColumnName("lockout_enabled");
            entity.Property(x => x.access_failed_count).HasColumnName("access_failed_count");
            entity.Property(x => x.display_name).HasColumnName("display_name").HasMaxLength(200).IsRequired();
            ConfigureNullableSfidProperty(entity.Property(x => x.platform_user_id), "platform_user_id");
            entity.HasIndex(x => x.created_at);
            entity.HasIndex(x => x.normalized_email);
            entity.HasIndex(x => x.platform_user_id);
        });

        modelBuilder.Entity<UserProfile>(entity =>
        {
            entity.ToTable("user_profiles");
            entity.HasKey(x => x.user_id);
            entity.Property(x => x.user_id).HasColumnName("user_id").HasSnowfakeConversion();
            ConfigureAuditableEntity(entity);
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.bio).HasColumnName("bio").HasMaxLength(2000);
        });
    }
}
