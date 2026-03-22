using Cephalon.Core.Contracts;
using Cephalon.Core.Models.Settings;
using Cephalon.Core.Persistence;
using FluentAssertions;

namespace Cephalon.Tests.Persistence;

public sealed class RecordHistoryPartitioningSqlTests
{
    [Theory]
    [InlineData("Npgsql.EntityFrameworkCore.PostgreSQL", DatabaseProviderKind.PostgreSql)]
    [InlineData("MySql.EntityFrameworkCore", DatabaseProviderKind.MySql)]
    [InlineData("Oracle.EntityFrameworkCore", DatabaseProviderKind.Oracle)]
    [InlineData("Microsoft.EntityFrameworkCore.SqlServer", DatabaseProviderKind.SqlServer)]
    [InlineData("Microsoft.EntityFrameworkCore.Sqlite", DatabaseProviderKind.Sqlite)]
    public void ResolveProviderKind_ShouldMapSupportedProviders(string activeProvider, DatabaseProviderKind expectedProvider)
    {
        var provider = RecordHistoryPartitioningSql.ResolveProviderKind(activeProvider);

        provider.Should().Be(expectedProvider);
    }

    [Fact]
    public void BuildCreateScripts_ShouldGeneratePartitionedPostgreSqlTable()
    {
        var scripts = RecordHistoryPartitioningSql.BuildCreateScripts(
            DatabaseProviderKind.PostgreSql,
            new RecordHistoryPartitioningOptions
            {
                EnsurePastPartitions = 1,
                EnsureFuturePartitions = 2
            },
            new DateTimeOffset(2026, 3, 22, 0, 0, 0, TimeSpan.Zero));

        scripts.Should().Contain(script => script.Contains("PARTITION BY RANGE (occurred_at)", StringComparison.Ordinal));
        scripts.Should().Contain(script => script.Contains("record_history_default", StringComparison.Ordinal));
        scripts.Should().Contain(script => script.Contains("record_history_202603", StringComparison.Ordinal));
        scripts.Should().Contain(script => script.Contains("record_history_202605", StringComparison.Ordinal));
    }

    [Fact]
    public void BuildCreateScripts_ShouldGenerateMySqlPartitionedTable()
    {
        var scripts = RecordHistoryPartitioningSql.BuildCreateScripts(
            DatabaseProviderKind.MySql,
            new RecordHistoryPartitioningOptions(),
            new DateTimeOffset(2026, 3, 22, 0, 0, 0, TimeSpan.Zero));

        scripts.Should().Contain(script => script.Contains("PARTITION BY RANGE COLUMNS(`occurred_at`)", StringComparison.Ordinal));
        scripts.Should().Contain(script => script.Contains("record_history_pmax", StringComparison.Ordinal));
    }

    [Fact]
    public void BuildCreateScripts_ShouldGenerateOracleIntervalPartitionedTable()
    {
        var scripts = RecordHistoryPartitioningSql.BuildCreateScripts(
            DatabaseProviderKind.Oracle,
            new RecordHistoryPartitioningOptions(),
            new DateTimeOffset(2026, 3, 22, 0, 0, 0, TimeSpan.Zero));

        scripts.Should().Contain(script => script.Contains("INTERVAL (NUMTOYMINTERVAL(1, 'MONTH'))", StringComparison.Ordinal));
        scripts.Should().Contain(script => script.Contains("TO_TIMESTAMP_TZ", StringComparison.Ordinal));
    }

    [Fact]
    public void BuildEnsurePartitionScripts_ShouldGenerateSqlServerSplitRangeCommands()
    {
        var scripts = RecordHistoryPartitioningSql.BuildEnsurePartitionScripts(
            DatabaseProviderKind.SqlServer,
            new RecordHistoryPartitioningOptions
            {
                EnsurePastPartitions = 0,
                EnsureFuturePartitions = 1
            },
            new DateTimeOffset(2026, 3, 22, 0, 0, 0, TimeSpan.Zero));

        scripts.Should().NotBeEmpty();
        scripts.Should().OnlyContain(script =>
            script.Contains("ALTER PARTITION FUNCTION [pf_record_history_occurred_at]()", StringComparison.Ordinal)
            && script.Contains("SPLIT RANGE", StringComparison.Ordinal));
    }

    [Fact]
    public void BuildCreateScripts_ShouldReturnEmptyForSqlite()
    {
        var scripts = RecordHistoryPartitioningSql.BuildCreateScripts(
            DatabaseProviderKind.Sqlite,
            new RecordHistoryPartitioningOptions(),
            DateTimeOffset.UtcNow);

        scripts.Should().BeEmpty();
    }
}
