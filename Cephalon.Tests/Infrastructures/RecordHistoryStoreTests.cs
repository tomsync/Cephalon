using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Tests.Infrastructures;

public sealed class RecordHistoryStoreTests
{
    [Fact]
    public async Task AppendAsync_ShouldPersistHistoryEntries()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<RecordHistoryDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var setupDbContext = new RecordHistoryDbContext(options))
        {
            await setupDbContext.Database.EnsureCreatedAsync();
        }

        var entry = new RecordHistoryEntry(
            id: GuidGenerator.NewGuid(),
            occurred_at: DateTimeOffset.UtcNow,
            action: "create",
            entity_name: "User",
            entity_type: "Neza.Entity.Users.User",
            object_name: "users",
            record_key: "2035004069060415488",
            partition_key: "tenant-1|Neza.Entity.Users.User",
            tenant_id: "tenant-1",
            actor_id: "system",
            correlation_id: "corr-1",
            before_json: null,
            after_json: """{"email":"user@example.com"}""",
            changed_columns_json: """["email"]""");

        await using (var writeDbContext = new RecordHistoryDbContext(options))
        {
            var store = new EfCoreRecordHistoryStore(writeDbContext);
            await store.AppendAsync([entry], CancellationToken.None);
        }

        await using (var verifyDbContext = new RecordHistoryDbContext(options))
        {
            var rows = await verifyDbContext.RecordHistory.ToListAsync();

            rows.Should().ContainSingle();
            rows[0].action.Should().Be("create");
            rows[0].entity_name.Should().Be("User");
            rows[0].record_key.Should().Be("2035004069060415488");
        }
    }
}
