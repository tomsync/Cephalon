using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Core.Interfaces;
using Cephalon.Extensions;
using Cephalon.Extensions.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Cephalon.Tests.Infrastructures;

public sealed class RecordHistoryCaptureTests
{
    [Fact]
    public async Task SaveChangesAsync_ShouldCaptureCreateAction()
    {
        var options = new DbContextOptionsBuilder<TestHistoryDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .Options;
        var dispatcher = new RecordingRecordHistoryDispatcher();

        await using var dbContext = new TestHistoryDbContext(options, new TestAbacContext("creator-1"), dispatcher);
        dbContext.Items.Add(new TestHistoryEntity { name = "first" });

        await dbContext.SaveChangesAsync();

        dispatcher.Entries.Should().HaveCount(1);
        dispatcher.Entries[0].action.Should().Be("create");
        dispatcher.Entries[0].entity_name.Should().Be(nameof(TestHistoryEntity));
        dispatcher.Entries[0].after_json.Should().NotBeNull();

        using var snapshot = JsonDocument.Parse(dispatcher.Entries[0].after_json!);
        snapshot.RootElement.GetProperty(nameof(TestHistoryEntity.name)).GetString().Should().Be("first");
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldCaptureUpdateDeleteAndRestoreActions()
    {
        var options = new DbContextOptionsBuilder<TestHistoryDbContext>()
            .UseInMemoryDatabase(GuidGenerator.NewString())
            .Options;
        var dispatcher = new RecordingRecordHistoryDispatcher();

        await using var dbContext = new TestHistoryDbContext(options, new TestAbacContext("editor-1"), dispatcher);
        var entity = new TestHistoryEntity { name = "first" };

        dbContext.Items.Add(entity);
        await dbContext.SaveChangesAsync();
        dispatcher.Clear();

        entity.name = "second";
        await dbContext.SaveChangesAsync();

        dispatcher.Entries.Should().ContainSingle();
        dispatcher.Entries[0].action.Should().Be("update");
        dispatcher.Entries[0].before_json.Should().NotBeNull();
        dispatcher.Entries[0].after_json.Should().NotBeNull();
        dispatcher.Entries[0].changed_columns_json.Should().NotBeNull();

        using (var beforeSnapshot = JsonDocument.Parse(dispatcher.Entries[0].before_json!))
        using (var afterSnapshot = JsonDocument.Parse(dispatcher.Entries[0].after_json!))
        {
            beforeSnapshot.RootElement.GetProperty(nameof(TestHistoryEntity.name)).GetString().Should().Be("first");
            afterSnapshot.RootElement.GetProperty(nameof(TestHistoryEntity.name)).GetString().Should().Be("second");
        }

        dispatcher.Clear();
        entity.MarkDeleted("editor-1");
        await dbContext.SaveChangesAsync();

        dispatcher.Entries.Should().ContainSingle();
        dispatcher.Entries[0].action.Should().Be("delete");

        dispatcher.Clear();
        entity.Restore();
        await dbContext.SaveChangesAsync();

        dispatcher.Entries.Should().ContainSingle();
        dispatcher.Entries[0].action.Should().Be("restore");
    }

    private sealed class TestHistoryDbContext : AuditableDbContextBase<TestHistoryDbContext>
    {
        public TestHistoryDbContext(
            DbContextOptions options,
            IAbacContext? abacContext,
            IRecordHistoryDispatcher dispatcher)
            : base(options, abacContext, dispatcher)
        {
        }

        public DbSet<TestHistoryEntity> Items => Set<TestHistoryEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<TestHistoryEntity>(entity =>
            {
                entity.ToTable("test_history_items");
                entity.HasKey(x => x.id);
                entity.Property(x => x.id).HasColumnName("id");
                entity.Property(x => x.name).HasColumnName("name").HasMaxLength(200).IsRequired();
                ConfigureAuditableEntity(entity);
            });
        }
    }

    private sealed class TestHistoryEntity : AuditableEntity
    {
        public Guid id { get; set; } = GuidGenerator.NewGuid();
        public string name { get; set; } = string.Empty;
    }

    private sealed class RecordingRecordHistoryDispatcher : IRecordHistoryDispatcher
    {
        private readonly List<RecordHistoryEntry> _entries = [];

        public IReadOnlyList<RecordHistoryEntry> Entries => _entries;

        public void Enqueue(IReadOnlyList<RecordHistoryEntry> entries)
            => _entries.AddRange(entries);

        public void Clear()
            => _entries.Clear();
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
