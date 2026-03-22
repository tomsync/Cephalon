using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Setup;
using Cephalon.Extensions;
using Cephalon.Extensions.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Tests.Infrastructures;

public class AuditableDbContextBaseTests
{
    [Fact]
    public async Task SaveChangesAsync_ShouldPopulateCreatedAuditFields()
    {
        var options = new DbContextOptionsBuilder<TestAuditDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .Options;

        await using var dbContext = new TestAuditDbContext(options, new TestAbacContext("creator-1"));
        var entity = new TestAuditEntity { name = "first" };

        dbContext.Items.Add(entity);
        await dbContext.SaveChangesAsync();

        entity.created_at.Should().NotBe(default);
        entity.created_by.Should().Be("creator-1");
        entity.updated_at.Should().BeNull();
        entity.updated_by.Should().BeNull();
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldPopulateUpdatedAuditFields_WithoutMutatingCreatedFields()
    {
        var options = new DbContextOptionsBuilder<TestAuditDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .Options;

        await using var dbContext = new TestAuditDbContext(options, new TestAbacContext("creator-1"));
        var entity = new TestAuditEntity { name = "first" };

        dbContext.Items.Add(entity);
        await dbContext.SaveChangesAsync();

        var createdAt = entity.created_at;
        var createdBy = entity.created_by;

        entity.name = "second";
        await dbContext.SaveChangesAsync();

        entity.created_at.Should().Be(createdAt);
        entity.created_by.Should().Be(createdBy);
        entity.updated_at.Should().NotBeNull();
        entity.updated_by.Should().Be("creator-1");
    }

    [Theory]
    [InlineData("Npgsql.EntityFrameworkCore.PostgreSQL", DatabaseProviderKind.PostgreSql)]
    [InlineData("MySql.EntityFrameworkCore", DatabaseProviderKind.MySql)]
    [InlineData("Oracle.EntityFrameworkCore", DatabaseProviderKind.Oracle)]
    [InlineData("Microsoft.EntityFrameworkCore.SqlServer", DatabaseProviderKind.SqlServer)]
    [InlineData("Microsoft.EntityFrameworkCore.Sqlite", DatabaseProviderKind.Sqlite)]
    [InlineData("Microsoft.EntityFrameworkCore.Cosmos", DatabaseProviderKind.CosmosDb)]
    [InlineData("MongoDB.EntityFrameworkCore", DatabaseProviderKind.MongoDb)]
    [InlineData("Microsoft.EntityFrameworkCore.InMemory", DatabaseProviderKind.InMemory)]
    [InlineData("Unknown.Provider", DatabaseProviderKind.Unknown)]
    public void ResolveDatabaseProvider_ShouldMapKnownProviderNames(string providerName, DatabaseProviderKind expectedProvider)
    {
        CephalonDbContextBase<TestAuditDbContext>.ResolveDatabaseProvider(providerName)
            .Should()
            .Be(expectedProvider);
    }

    [Fact]
    public void UseConfiguredDatabase_ShouldAllowInMemoryWithoutConnectionString()
    {
        var optionsBuilder = new DbContextOptionsBuilder<TestAuditDbContext>();

        optionsBuilder.UseConfiguredDatabase(DatabaseProviderKind.InMemory, connectionString: null, databaseName: "audit-tests");

        optionsBuilder.Options.Extensions.Should().NotBeEmpty();
    }

    private sealed class TestAuditDbContext : AuditableDbContextBase<TestAuditDbContext>
    {
        public TestAuditDbContext(
            DbContextOptions options,
            IAbacContext? abacContext = null)
            : base(options, abacContext)
        {
        }

        public DbSet<TestAuditEntity> Items => Set<TestAuditEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<TestAuditEntity>(entity =>
            {
                entity.ToTable("test_items");
                entity.HasKey(x => x.id);
                entity.Property(x => x.id).HasColumnName("id");
                entity.Property(x => x.name).HasColumnName("name").HasMaxLength(200).IsRequired();
                ConfigureAuditableEntity(entity);
            });
        }
    }

    private sealed class TestAuditEntity : AuditableEntity
    {
        public Guid id { get; set; } = GuidGenerator.NewGuid();
        public string name { get; set; } = string.Empty;
    }

    private sealed class TestAbacContext : IAbacContext
    {
        public TestAbacContext(string? userId)
        {
            UserId = userId;
        }

        public string? UserId { get; }
        public string? TenantId => null;
        public bool IsAuthenticated => !string.IsNullOrWhiteSpace(UserId);
        public bool IsSystem => false;
        public IReadOnlySet<string> Roles { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyDictionary<string, string[]> Attributes { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal);

        public bool HasRole(string role) => false;

        public bool HasAttribute(string key, string? value = null) => false;
    }
}
