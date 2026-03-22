using Microsoft.EntityFrameworkCore;
using Neza.Entity.Identity;
using Neza.Entity.Users;
using Cephalon.Core.Contracts;
using Snowfake.ix;
using Snowfake.ef;

namespace Cephalon.Core.Infrastructures;

public partial class WriteDbContext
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
            entity.HasIndex(x => new { x.tenant_id, x.normalized_user_name }).IsUnique();
            entity.HasIndex(x => new { x.tenant_id, x.normalized_email }).IsUnique();
            entity.HasIndex(x => x.platform_user_id);
            entity.HasIndex(x => x.created_at);
        });

        modelBuilder.Entity<UserProfile>(entity =>
        {
            entity.ToTable("user_profiles");
            entity.HasKey(x => x.user_id);
            entity.Property(x => x.user_id).HasColumnName("user_id").HasSnowfakeConversion();
            ConfigureAuditableEntity(entity);
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.bio).HasColumnName("bio").HasMaxLength(2000);
            entity.HasOne<User>()
                .WithOne()
                .HasForeignKey<UserProfile>(x => x.user_id);
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("roles");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.name).HasColumnName("name").HasMaxLength(256).IsRequired();
            entity.Property(x => x.normalized_name).HasColumnName("normalized_name").HasMaxLength(256).IsRequired();
            entity.Property(x => x.concurrency_stamp).HasColumnName("concurrency_stamp").HasMaxLength(256).IsConcurrencyToken();
            entity.HasIndex(x => new { x.tenant_id, x.normalized_name }).IsUnique();
        });

        modelBuilder.Entity<UserClaim>(entity =>
        {
            entity.ToTable("user_claims");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id");
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.user_id).HasColumnName("user_id").HasSnowfakeConversion();
            entity.Property(x => x.claim_type).HasColumnName("claim_type").HasMaxLength(256).IsRequired();
            entity.Property(x => x.claim_value).HasColumnName("claim_value");
            entity.HasIndex(x => x.user_id);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.user_id)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.ToTable("user_roles");
            entity.HasKey(x => new { x.user_id, x.role_id });
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.user_id).HasColumnName("user_id").HasSnowfakeConversion();
            entity.Property(x => x.role_id).HasColumnName("role_id").HasSnowfakeConversion();
            entity.HasIndex(x => x.role_id);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.user_id)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Role>()
                .WithMany()
                .HasForeignKey(x => x.role_id)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserLogin>(entity =>
        {
            entity.ToTable("user_logins");
            entity.HasKey(x => new { x.tenant_id, x.login_provider, x.provider_key });
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.login_provider).HasColumnName("login_provider").HasMaxLength(128);
            entity.Property(x => x.provider_key).HasColumnName("provider_key").HasMaxLength(256);
            entity.Property(x => x.provider_display_name).HasColumnName("provider_display_name").HasMaxLength(256);
            entity.Property(x => x.user_id).HasColumnName("user_id").HasSnowfakeConversion();
            entity.HasIndex(x => x.user_id);
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.user_id)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserToken>(entity =>
        {
            entity.ToTable("user_tokens");
            entity.HasKey(x => new { x.tenant_id, x.user_id, x.login_provider, x.name });
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.user_id).HasColumnName("user_id").HasSnowfakeConversion();
            entity.Property(x => x.login_provider).HasColumnName("login_provider").HasMaxLength(128);
            entity.Property(x => x.name).HasColumnName("name").HasMaxLength(128);
            entity.Property(x => x.value).HasColumnName("value");
            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.user_id)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RoleClaim>(entity =>
        {
            entity.ToTable("role_claims");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id");
            ConfigureTenantOwnedEntity(entity);
            entity.Property(x => x.role_id).HasColumnName("role_id").HasSnowfakeConversion();
            entity.Property(x => x.claim_type).HasColumnName("claim_type").HasMaxLength(256).IsRequired();
            entity.Property(x => x.claim_value).HasColumnName("claim_value");
            entity.HasIndex(x => x.role_id);
            entity.HasOne<Role>()
                .WithMany()
                .HasForeignKey(x => x.role_id)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantEntity>(entity =>
        {
            entity.ToTable("tenants");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            entity.Property(x => x.name).HasColumnName("name").HasMaxLength(200).IsRequired();
            entity.Property(x => x.slug).HasColumnName("slug").HasMaxLength(128).IsRequired();
            entity.Property(x => x.normalized_slug).HasColumnName("normalized_slug").HasMaxLength(128).IsRequired();
            entity.Property(x => x.owner_user_id).HasColumnName("owner_user_id").HasMaxLength(128);
            entity.Property(x => x.tier).HasColumnName("tier").HasMaxLength(64);
            entity.Property(x => x.deployment_mode).HasColumnName("deployment_mode");
            entity.Property(x => x.enabled).HasColumnName("enabled");
            entity.HasIndex(x => x.normalized_slug).IsUnique();
        });

        modelBuilder.Entity<TenantDomainEntity>(entity =>
        {
            entity.ToTable("tenant_domains");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            entity.Property(x => x.tenant_id).HasColumnName("tenant_id").HasSnowfakeConversion().IsRequired();
            entity.Property(x => x.host).HasColumnName("host").HasMaxLength(255).IsRequired();
            entity.Property(x => x.normalized_host).HasColumnName("normalized_host").HasMaxLength(255).IsRequired();
            entity.Property(x => x.kind).HasColumnName("kind");
            entity.Property(x => x.is_primary).HasColumnName("is_primary");
            entity.Property(x => x.is_verified).HasColumnName("is_verified");
            entity.Property(x => x.is_system_owned).HasColumnName("is_system_owned");
            entity.HasIndex(x => x.normalized_host).IsUnique();
            entity.HasIndex(x => new { x.tenant_id, x.is_primary });
        });

        modelBuilder.Entity<TenantDatabaseMappingEntity>(entity =>
        {
            entity.ToTable("tenant_database_mappings");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            entity.Property(x => x.tenant_id).HasColumnName("tenant_id").HasSnowfakeConversion().IsRequired();
            entity.Property(x => x.database_role).HasColumnName("database_role").HasMaxLength(64).IsRequired();
            entity.Property(x => x.provider).HasColumnName("provider");
            entity.Property(x => x.connection_string_name).HasColumnName("connection_string_name").HasMaxLength(128);
            entity.Property(x => x.connection_string).HasColumnName("connection_string");
            entity.Property(x => x.database_name).HasColumnName("database_name").HasMaxLength(128);
            entity.Property(x => x.enabled).HasColumnName("enabled");
            entity.HasIndex(x => new { x.tenant_id, x.database_role }).IsUnique();
        });

        modelBuilder.Entity<TenantModuleSubscriptionEntity>(entity =>
        {
            entity.ToTable("tenant_module_subscriptions");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            entity.Property(x => x.tenant_id).HasColumnName("tenant_id").HasSnowfakeConversion().IsRequired();
            entity.Property(x => x.module_key).HasColumnName("module_key").HasMaxLength(128).IsRequired();
            entity.Property(x => x.enabled).HasColumnName("enabled");
            entity.Property(x => x.plan_code).HasColumnName("plan_code").HasMaxLength(64);
            entity.Property(x => x.effective_from).HasColumnName("effective_from");
            entity.Property(x => x.effective_until).HasColumnName("effective_until");
            entity.Property(x => x.configuration_json).HasColumnName("configuration_json");
            entity.HasIndex(x => new { x.tenant_id, x.module_key }).IsUnique();
            entity.HasIndex(x => new { x.tenant_id, x.enabled });
            entity.HasIndex(x => x.effective_until);
        });

        modelBuilder.Entity<PlatformUserEntity>(entity =>
        {
            entity.ToTable("platform_users");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            entity.Property(x => x.primary_email).HasColumnName("primary_email").HasMaxLength(320).IsRequired();
            entity.Property(x => x.normalized_primary_email).HasColumnName("normalized_primary_email").HasMaxLength(320).IsRequired();
            entity.Property(x => x.user_name).HasColumnName("user_name").HasMaxLength(256);
            entity.Property(x => x.normalized_user_name).HasColumnName("normalized_user_name").HasMaxLength(256);
            entity.Property(x => x.display_name).HasColumnName("display_name").HasMaxLength(200).IsRequired();
            entity.Property(x => x.phone_number).HasColumnName("phone_number").HasMaxLength(32);
            ConfigureNullableSfidProperty(entity.Property(x => x.default_tenant_id), "default_tenant_id");
            entity.Property(x => x.enabled).HasColumnName("enabled");
            entity.Property(x => x.last_signed_in_at).HasColumnName("last_signed_in_at");
            entity.HasIndex(x => x.normalized_primary_email).IsUnique();
            entity.HasIndex(x => x.normalized_user_name).IsUnique();
            entity.HasIndex(x => x.default_tenant_id);
        });

        modelBuilder.Entity<TenantMembershipEntity>(entity =>
        {
            entity.ToTable("tenant_memberships");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            entity.Property(x => x.tenant_id).HasColumnName("tenant_id").HasSnowfakeConversion().IsRequired();
            entity.Property(x => x.platform_user_id).HasColumnName("platform_user_id").HasSnowfakeConversion().IsRequired();
            entity.Property(x => x.tenant_user_id).HasColumnName("tenant_user_id").HasMaxLength(128);
            entity.Property(x => x.status).HasColumnName("status");
            entity.Property(x => x.is_owner).HasColumnName("is_owner");
            entity.Property(x => x.joined_at).HasColumnName("joined_at");
            entity.Property(x => x.last_seen_at).HasColumnName("last_seen_at");
            entity.HasIndex(x => new { x.tenant_id, x.platform_user_id }).IsUnique();
            entity.HasIndex(x => x.platform_user_id);
            entity.HasIndex(x => new { x.tenant_id, x.status });
            entity.HasIndex(x => new { x.tenant_id, x.is_owner });
            entity.HasIndex(x => new { x.tenant_id, x.tenant_user_id });
        });

        modelBuilder.Entity<TenantRoleAssignmentEntity>(entity =>
        {
            entity.ToTable("tenant_role_assignments");
            entity.HasKey(x => x.id);
            entity.Property(x => x.id).HasColumnName("id").HasSnowfakeKey();
            ConfigureAuditableEntity(entity);
            entity.Property(x => x.tenant_membership_id).HasColumnName("tenant_membership_id").HasSnowfakeConversion().IsRequired();
            entity.Property(x => x.tenant_id).HasColumnName("tenant_id").HasSnowfakeConversion().IsRequired();
            entity.Property(x => x.platform_user_id).HasColumnName("platform_user_id").HasSnowfakeConversion().IsRequired();
            entity.Property(x => x.role_name).HasColumnName("role_name").HasMaxLength(128).IsRequired();
            entity.Property(x => x.normalized_role_name).HasColumnName("normalized_role_name").HasMaxLength(128).IsRequired();
            entity.HasIndex(x => new { x.tenant_membership_id, x.normalized_role_name }).IsUnique();
            entity.HasIndex(x => new { x.tenant_id, x.platform_user_id });
            entity.HasOne<TenantMembershipEntity>()
                .WithMany()
                .HasForeignKey(x => x.tenant_membership_id)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
