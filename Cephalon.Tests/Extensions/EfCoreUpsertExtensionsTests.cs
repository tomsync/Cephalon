using Cephalon.Core.Contracts;
using Cephalon.Core.Extensions;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Tests.Extensions;

public sealed class EfCoreUpsertExtensionsTests
{
    [Fact]
    public async Task UpsertAsync_ShouldStageInsert_WhenMatchDoesNotExist()
    {
        await using var dbContext = CreateInMemoryDbContext();

        var result = await dbContext.Items.UpsertAsync(
            x => x.slug == "alpha",
            create: () => new TestUpsertEntity
            {
                id = GuidGenerator.NewGuid(),
                slug = "alpha",
                name = "Alpha",
                hits = 1
            },
            update: existing => existing.name = "should-not-run");

        result.WasCreated.Should().BeTrue();
        result.ExecutionPath.Should().Be(EfCoreUpsertExecutionPath.TrackedEntity);
        result.Entity.Should().NotBeNull();
        dbContext.Entry(result.Entity!).State.Should().Be(EntityState.Added);

        await dbContext.SaveChangesAsync();

        var stored = await dbContext.Items.SingleAsync(x => x.slug == "alpha");
        stored.name.Should().Be("Alpha");
        stored.hits.Should().Be(1);
    }

    [Fact]
    public async Task UpsertAsync_ShouldFallbackToTrackedUpdate_WhenSetBasedUpdateCannotRun()
    {
        await using var dbContext = CreateInMemoryDbContext();
        dbContext.Items.Add(new TestUpsertEntity
        {
            id = GuidGenerator.NewGuid(),
            slug = "alpha",
            name = "Alpha",
            hits = 1
        });
        await dbContext.SaveChangesAsync();

        var result = await dbContext.Items.UpsertAsync(
            x => x.slug == "alpha",
            create: () => new TestUpsertEntity
            {
                id = GuidGenerator.NewGuid(),
                slug = "alpha",
                name = "Created",
                hits = 99
            },
            update: existing =>
            {
                existing.name = "Updated";
                existing.hits += 1;
            },
            setBasedUpdateExpression: calls => calls
                .SetProperty(x => x.name, "Fast")
                .SetProperty(x => x.hits, 9));

        result.WasUpdated.Should().BeTrue();
        result.ExecutionPath.Should().Be(EfCoreUpsertExecutionPath.TrackedEntity);
        result.Entity.Should().NotBeNull();
        result.Entity!.name.Should().Be("Updated");
        result.Entity.hits.Should().Be(2);

        await dbContext.SaveChangesAsync();

        var stored = await dbContext.Items.SingleAsync(x => x.slug == "alpha");
        stored.name.Should().Be("Updated");
        stored.hits.Should().Be(2);
    }

    [Fact]
    public async Task UpsertAsync_ShouldUseSetBasedUpdate_WhenRelationalProviderSupportsIt()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var seedDbContext = CreateSqliteDbContext(connection))
        {
            seedDbContext.Items.Add(new TestUpsertEntity
            {
                id = GuidGenerator.NewGuid(),
                slug = "alpha",
                name = "Alpha",
                hits = 1
            });
            await seedDbContext.SaveChangesAsync();
        }

        await using var dbContext = CreateSqliteDbContext(connection);

        var result = await dbContext.Items.UpsertAsync(
            x => x.slug == "alpha",
            create: () => new TestUpsertEntity
            {
                id = GuidGenerator.NewGuid(),
                slug = "alpha",
                name = "Created",
                hits = 99
            },
            update: existing =>
            {
                existing.name = "Tracked";
                existing.hits = 77;
            },
            setBasedUpdateExpression: calls => calls
                .SetProperty(x => x.name, "Fast")
                .SetProperty(x => x.hits, 9),
            options: new EfCoreUpsertOptions
            {
                LoadEntityAfterSetBasedUpdate = true
            });

        result.WasUpdated.Should().BeTrue();
        result.ExecutionPath.Should().Be(EfCoreUpsertExecutionPath.SetBasedUpdate);
        result.AffectedRows.Should().Be(1);
        result.Entity.Should().NotBeNull();
        result.Entity!.name.Should().Be("Fast");
        result.Entity.hits.Should().Be(9);

        var stored = await dbContext.Items.SingleAsync(x => x.slug == "alpha");
        stored.name.Should().Be("Fast");
        stored.hits.Should().Be(9);
    }

    [Fact]
    public async Task UpsertAsync_ShouldSkipSetBasedUpdate_WhenMatchingEntityIsAlreadyTracked()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = CreateSqliteDbContext(connection);

        dbContext.Items.Add(new TestUpsertEntity
        {
            id = GuidGenerator.NewGuid(),
            slug = "alpha",
            name = "Alpha",
            hits = 1
        });
        await dbContext.SaveChangesAsync();

        var tracked = await dbContext.Items.SingleAsync(x => x.slug == "alpha");

        var result = await dbContext.Items.UpsertAsync(
            x => x.slug == "alpha",
            create: () => new TestUpsertEntity
            {
                id = GuidGenerator.NewGuid(),
                slug = "alpha",
                name = "Created",
                hits = 99
            },
            update: existing =>
            {
                existing.name = "Tracked";
                existing.hits = 2;
            },
            setBasedUpdateExpression: calls => calls
                .SetProperty(x => x.name, "Fast")
                .SetProperty(x => x.hits, 9));

        result.WasUpdated.Should().BeTrue();
        result.ExecutionPath.Should().Be(EfCoreUpsertExecutionPath.TrackedEntity);
        result.Entity.Should().BeSameAs(tracked);
        tracked.name.Should().Be("Tracked");
        tracked.hits.Should().Be(2);

        await dbContext.SaveChangesAsync();

        var stored = await dbContext.Items.SingleAsync(x => x.slug == "alpha");
        stored.name.Should().Be("Tracked");
        stored.hits.Should().Be(2);
    }

    private static TestUpsertDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<TestUpsertDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .Options;

        return new TestUpsertDbContext(options);
    }

    private static TestUpsertDbContext CreateSqliteDbContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<TestUpsertDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new TestUpsertDbContext(options);
        dbContext.Database.EnsureCreated();
        return dbContext;
    }

    private sealed class TestUpsertDbContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<TestUpsertEntity> Items => Set<TestUpsertEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<TestUpsertEntity>(entity =>
            {
                entity.ToTable("test_upsert_items");
                entity.HasKey(x => x.id);
                entity.Property(x => x.id).HasColumnName("id");
                entity.Property(x => x.slug).HasColumnName("slug").HasMaxLength(128).IsRequired();
                entity.Property(x => x.name).HasColumnName("name").HasMaxLength(200).IsRequired();
                entity.Property(x => x.hits).HasColumnName("hits");
                entity.HasIndex(x => x.slug).IsUnique();
            });
        }
    }

    private sealed class TestUpsertEntity
    {
        public Guid id { get; set; }
        public string slug { get; set; } = string.Empty;
        public string name { get; set; } = string.Empty;
        public int hits { get; set; }
    }
}
