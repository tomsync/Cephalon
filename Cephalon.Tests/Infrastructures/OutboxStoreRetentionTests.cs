using Cephalon.Core.Contracts;
using Cephalon.Core.Infrastructures;
using Cephalon.Extensions;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cephalon.Tests.Infrastructures;

public sealed class OutboxStoreRetentionTests
{
    [Fact]
    public async Task DeleteProcessedMessagesAsync_ShouldDeleteOnlyProcessedRowsOlderThanCutoff()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<OutboxDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var seedDbContext = new OutboxDbContext(options))
        {
            await seedDbContext.Database.EnsureCreatedAsync();

            seedDbContext.Outbox.AddRange(
                new OutboxMessageEntity
                {
                    Id = GuidGenerator.NewGuid(),
                    OccurredAt = DateTimeOffset.UtcNow.AddDays(-10),
                    Type = "test.old",
                    Payload = "{}",
                    ProcessedAt = DateTimeOffset.UtcNow.AddDays(-8)
                },
                new OutboxMessageEntity
                {
                    Id = GuidGenerator.NewGuid(),
                    OccurredAt = DateTimeOffset.UtcNow.AddDays(-2),
                    Type = "test.recent",
                    Payload = "{}",
                    ProcessedAt = DateTimeOffset.UtcNow.AddHours(-6)
                },
                new OutboxMessageEntity
                {
                    Id = GuidGenerator.NewGuid(),
                    OccurredAt = DateTimeOffset.UtcNow.AddDays(-1),
                    Type = "test.pending",
                    Payload = "{}",
                    ProcessedAt = null
                });

            await seedDbContext.SaveChangesAsync();
        }

        await using (var cleanupDbContext = new OutboxDbContext(options))
        {
            var store = new EfCoreSeparateOutboxStore(cleanupDbContext);

            var deletedCount = await store.DeleteProcessedMessagesAsync(DateTimeOffset.UtcNow.AddDays(-1), 100, CancellationToken.None);

            deletedCount.Should().Be(1);
        }

        await using (var verifyDbContext = new OutboxDbContext(options))
        {
            var rows = await verifyDbContext.Outbox
                .OrderBy(x => x.Type)
                .ToListAsync();

            rows.Should().HaveCount(2);
            rows.Select(x => x.Type).Should().BeEquivalentTo(["test.pending", "test.recent"]);
        }
    }

    [Fact]
    public async Task DeleteProcessedMessagesAsync_ShouldRespectBatchSize_ByOldestProcessedRowsFirst()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<OutboxDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var seedDbContext = new OutboxDbContext(options))
        {
            await seedDbContext.Database.EnsureCreatedAsync();

            seedDbContext.Outbox.AddRange(
                new OutboxMessageEntity
                {
                    Id = GuidGenerator.NewGuid(),
                    OccurredAt = DateTimeOffset.UtcNow.AddDays(-10),
                    Type = "test.oldest",
                    Payload = "{}",
                    ProcessedAt = DateTimeOffset.UtcNow.AddDays(-9)
                },
                new OutboxMessageEntity
                {
                    Id = GuidGenerator.NewGuid(),
                    OccurredAt = DateTimeOffset.UtcNow.AddDays(-8),
                    Type = "test.older",
                    Payload = "{}",
                    ProcessedAt = DateTimeOffset.UtcNow.AddDays(-7)
                },
                new OutboxMessageEntity
                {
                    Id = GuidGenerator.NewGuid(),
                    OccurredAt = DateTimeOffset.UtcNow.AddDays(-1),
                    Type = "test.recent",
                    Payload = "{}",
                    ProcessedAt = DateTimeOffset.UtcNow.AddHours(-2)
                });

            await seedDbContext.SaveChangesAsync();
        }

        await using (var cleanupDbContext = new OutboxDbContext(options))
        {
            var store = new EfCoreSeparateOutboxStore(cleanupDbContext);

            var deletedCount = await store.DeleteProcessedMessagesAsync(DateTimeOffset.UtcNow.AddDays(-1), 1, CancellationToken.None);

            deletedCount.Should().Be(1);
        }

        await using (var verifyDbContext = new OutboxDbContext(options))
        {
            var rows = await verifyDbContext.Outbox
                .OrderBy(x => x.Type)
                .ToListAsync();

            rows.Should().HaveCount(2);
            rows.Select(x => x.Type).Should().BeEquivalentTo(["test.older", "test.recent"]);
        }
    }
}
