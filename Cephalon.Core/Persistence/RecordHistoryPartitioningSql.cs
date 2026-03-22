using Cephalon.Core.Contracts;
using Cephalon.Core.Models.Settings;
using System.Globalization;

namespace Cephalon.Core.Persistence;

public static class RecordHistoryPartitioningSql
{
    public static IReadOnlyList<string> BuildCreateScripts(
        DatabaseProviderKind provider,
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
        => provider switch
        {
            DatabaseProviderKind.PostgreSql => BuildPostgreSqlCreateScripts(options, utcNow),
            DatabaseProviderKind.MySql => BuildMySqlCreateScripts(options, utcNow),
            DatabaseProviderKind.Oracle => BuildOracleCreateScripts(utcNow),
            DatabaseProviderKind.SqlServer => BuildSqlServerCreateScripts(options, utcNow),
            DatabaseProviderKind.Sqlite => Array.Empty<string>(),
            _ => Array.Empty<string>()
        };

    public static IReadOnlyList<string> BuildDropScripts(DatabaseProviderKind provider)
        => provider switch
        {
            DatabaseProviderKind.PostgreSql => ["DROP TABLE IF EXISTS record_history CASCADE;"],
            DatabaseProviderKind.MySql => ["DROP TABLE IF EXISTS `record_history`;"],
            DatabaseProviderKind.Oracle => BuildOracleDropScripts(),
            DatabaseProviderKind.SqlServer => BuildSqlServerDropScripts(),
            DatabaseProviderKind.Sqlite => ["DROP TABLE IF EXISTS \"record_history\";"],
            _ => ["DROP TABLE IF EXISTS record_history;"]
        };

    public static IReadOnlyList<string> BuildEnsurePartitionScripts(
        DatabaseProviderKind provider,
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
        => provider switch
        {
            DatabaseProviderKind.PostgreSql => BuildPostgreSqlEnsurePartitionScripts(options, utcNow),
            DatabaseProviderKind.MySql => BuildMySqlEnsurePartitionScripts(options, utcNow),
            DatabaseProviderKind.Oracle => Array.Empty<string>(),
            DatabaseProviderKind.SqlServer => BuildSqlServerEnsurePartitionScripts(options, utcNow),
            _ => Array.Empty<string>()
        };

    public static DatabaseProviderKind ResolveProviderKind(string? activeProvider)
    {
        if (string.IsNullOrWhiteSpace(activeProvider))
            return DatabaseProviderKind.Unknown;

        if (activeProvider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.PostgreSql;

        if (activeProvider.Contains("MySql", StringComparison.OrdinalIgnoreCase)
            || activeProvider.Contains("MySQL", StringComparison.OrdinalIgnoreCase))
        {
            return DatabaseProviderKind.MySql;
        }

        if (activeProvider.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.Oracle;

        if (activeProvider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.SqlServer;

        if (activeProvider.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
            return DatabaseProviderKind.Sqlite;

        return DatabaseProviderKind.Unknown;
    }

    private static IReadOnlyList<string> BuildPostgreSqlCreateScripts(
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
    {
        var commands = new List<string>
        {
            """
            CREATE TABLE IF NOT EXISTS record_history (
                occurred_at timestamp with time zone NOT NULL,
                id uuid NOT NULL,
                action character varying(32) NOT NULL,
                entity_name character varying(256) NOT NULL,
                entity_type character varying(1024) NOT NULL,
                object_name character varying(256) NOT NULL,
                record_key character varying(2048) NOT NULL,
                partition_key character varying(2048) NOT NULL,
                tenant_id character varying(256) NULL,
                actor_id character varying(256) NULL,
                correlation_id character varying(256) NULL,
                before_json text NULL,
                after_json text NULL,
                changed_columns_json text NULL,
                CONSTRAINT "PK_record_history" PRIMARY KEY (occurred_at, id)
            ) PARTITION BY RANGE (occurred_at);
            """,
            """
            CREATE TABLE IF NOT EXISTS record_history_default
            PARTITION OF record_history DEFAULT;
            """,
            """
            CREATE INDEX IF NOT EXISTS ix_record_history_id
            ON record_history (id);
            """,
            """
            CREATE INDEX IF NOT EXISTS ix_record_history_correlation_id
            ON record_history (correlation_id);
            """,
            """
            CREATE INDEX IF NOT EXISTS ix_record_history_partition_entity_record_occurred_at_id
            ON record_history (partition_key, entity_type, record_key, occurred_at DESC, id DESC);
            """
        };

        commands.AddRange(BuildPostgreSqlEnsurePartitionScripts(options, utcNow));
        return commands;
    }

    private static IReadOnlyList<string> BuildPostgreSqlEnsurePartitionScripts(
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
        => ResolveMonthlyPartitionStarts(options, utcNow)
            .Select(BuildPostgreSqlEnsureSinglePartitionScript)
            .ToArray();

    private static string BuildPostgreSqlEnsureSinglePartitionScript(DateTimeOffset partitionStartUtc)
    {
        var partitionEndUtc = partitionStartUtc.AddMonths(1);
        var partitionName = BuildPartitionName(partitionStartUtc);
        return string.Create(CultureInfo.InvariantCulture, $"""
            CREATE TABLE IF NOT EXISTS {partitionName}
            PARTITION OF record_history
            FOR VALUES FROM ('{partitionStartUtc:yyyy-MM-dd HH:mm:ssK}') TO ('{partitionEndUtc:yyyy-MM-dd HH:mm:ssK}');
            """);
    }

    private static IReadOnlyList<string> BuildMySqlCreateScripts(
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
    {
        var firstTrackedMonthEndUtc = AlignToMonthStart(utcNow).AddMonths(1);
        var firstTrackedPartitionName = BuildPartitionName(AlignToMonthStart(utcNow));

        var commands = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture, $"""
                CREATE TABLE IF NOT EXISTS `record_history` (
                    `occurred_at` datetime(6) NOT NULL,
                    `id` char(36) NOT NULL,
                    `action` varchar(32) NOT NULL,
                    `entity_name` varchar(256) NOT NULL,
                    `entity_type` varchar(1024) NOT NULL,
                    `object_name` varchar(256) NOT NULL,
                    `record_key` varchar(2048) NOT NULL,
                    `partition_key` varchar(2048) NOT NULL,
                    `tenant_id` varchar(256) NULL,
                    `actor_id` varchar(256) NULL,
                    `correlation_id` varchar(256) NULL,
                    `before_json` longtext NULL,
                    `after_json` longtext NULL,
                    `changed_columns_json` longtext NULL,
                    PRIMARY KEY (`occurred_at`, `id`),
                    KEY `ix_record_history_id` (`id`),
                    KEY `ix_record_history_correlation_id` (`correlation_id`),
                    KEY `ix_record_history_partition_entity_record_occurred_at_id` (`partition_key`, `entity_type`, `record_key`, `occurred_at`, `id`)
                )
                PARTITION BY RANGE COLUMNS(`occurred_at`) (
                    PARTITION `{firstTrackedPartitionName}` VALUES LESS THAN ('{firstTrackedMonthEndUtc:yyyy-MM-dd HH:mm:ss}'),
                    PARTITION `record_history_pmax` VALUES LESS THAN (MAXVALUE)
                );
                """)
        };

        commands.AddRange(BuildMySqlEnsurePartitionScripts(options, utcNow));
        return commands;
    }

    private static IReadOnlyList<string> BuildMySqlEnsurePartitionScripts(
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
        => ResolveMonthlyPartitionStarts(options, utcNow)
            .Select(BuildMySqlEnsureSinglePartitionScript)
            .ToArray();

    private static string BuildMySqlEnsureSinglePartitionScript(DateTimeOffset partitionStartUtc)
    {
        var partitionName = BuildPartitionName(partitionStartUtc);
        var partitionEndUtc = partitionStartUtc.AddMonths(1);

        return string.Create(CultureInfo.InvariantCulture, $"""
            SET @record_history_partition_name = '{partitionName}';
            SET @record_history_partition_boundary = '{partitionEndUtc:yyyy-MM-dd HH:mm:ss}';
            SET @record_history_partition_sql = (
                SELECT IF(
                    EXISTS(
                        SELECT 1
                        FROM information_schema.PARTITIONS
                        WHERE TABLE_SCHEMA = DATABASE()
                          AND TABLE_NAME = 'record_history'
                          AND PARTITION_NAME = @record_history_partition_name
                    ),
                    'SELECT 1',
                    CONCAT(
                        'ALTER TABLE `record_history` REORGANIZE PARTITION `record_history_pmax` INTO (',
                        'PARTITION `', @record_history_partition_name, '` VALUES LESS THAN (''', @record_history_partition_boundary, '''), ',
                        'PARTITION `record_history_pmax` VALUES LESS THAN (MAXVALUE))'
                    )
                )
            );
            PREPARE record_history_partition_stmt FROM @record_history_partition_sql;
            EXECUTE record_history_partition_stmt;
            DEALLOCATE PREPARE record_history_partition_stmt;
            """);
    }

    private static IReadOnlyList<string> BuildOracleCreateScripts(DateTimeOffset utcNow)
    {
        var seedBoundaryUtc = AlignToMonthStart(utcNow).AddMonths(-1);

        return
        [
            string.Create(CultureInfo.InvariantCulture, $"""
            CREATE TABLE record_history (
                occurred_at TIMESTAMP WITH TIME ZONE NOT NULL,
                id RAW(16) NOT NULL,
                action VARCHAR2(32 CHAR) NOT NULL,
                entity_name VARCHAR2(256 CHAR) NOT NULL,
                entity_type VARCHAR2(1024 CHAR) NOT NULL,
                object_name VARCHAR2(256 CHAR) NOT NULL,
                record_key VARCHAR2(2048 CHAR) NOT NULL,
                partition_key VARCHAR2(2048 CHAR) NOT NULL,
                tenant_id VARCHAR2(256 CHAR) NULL,
                actor_id VARCHAR2(256 CHAR) NULL,
                correlation_id VARCHAR2(256 CHAR) NULL,
                before_json CLOB NULL,
                after_json CLOB NULL,
                changed_columns_json CLOB NULL,
                CONSTRAINT PK_record_history PRIMARY KEY (occurred_at, id)
            )
            PARTITION BY RANGE (occurred_at)
            INTERVAL (NUMTOYMINTERVAL(1, 'MONTH'))
            (
                PARTITION record_history_seed VALUES LESS THAN (
                    TO_TIMESTAMP_TZ('{seedBoundaryUtc:yyyy-MM-dd HH:mm:ss +00:00}', 'YYYY-MM-DD HH24:MI:SS TZH:TZM')
                )
            );
            """),
            """
            CREATE INDEX ix_record_history_id ON record_history (id);
            """,
            """
            CREATE INDEX ix_record_history_correlation_id ON record_history (correlation_id);
            """,
            """
            CREATE INDEX ix_record_history_partition_entity_record_occurred_at_id
            ON record_history (partition_key, entity_type, record_key, occurred_at DESC, id DESC);
            """
        ];
    }

    private static IReadOnlyList<string> BuildSqlServerCreateScripts(
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
    {
        var commands = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture, $"""
                IF NOT EXISTS (SELECT 1 FROM sys.partition_functions WHERE name = N'pf_record_history_occurred_at')
                    CREATE PARTITION FUNCTION [pf_record_history_occurred_at](datetimeoffset)
                    AS RANGE RIGHT FOR VALUES (N'{AlignToMonthStart(utcNow).AddMonths(1):yyyy-MM-ddTHH:mm:sszzz}');
                """),
            """
            IF NOT EXISTS (SELECT 1 FROM sys.partition_schemes WHERE name = N'ps_record_history_occurred_at')
                CREATE PARTITION SCHEME [ps_record_history_occurred_at]
                AS PARTITION [pf_record_history_occurred_at]
                ALL TO ([PRIMARY]);
            """,
            """
            IF OBJECT_ID(N'[dbo].[record_history]', N'U') IS NULL
            CREATE TABLE [dbo].[record_history] (
                [occurred_at] datetimeoffset NOT NULL,
                [id] uniqueidentifier NOT NULL,
                [action] nvarchar(32) NOT NULL,
                [entity_name] nvarchar(256) NOT NULL,
                [entity_type] nvarchar(1024) NOT NULL,
                [object_name] nvarchar(256) NOT NULL,
                [record_key] nvarchar(2048) NOT NULL,
                [partition_key] nvarchar(2048) NOT NULL,
                [tenant_id] nvarchar(256) NULL,
                [actor_id] nvarchar(256) NULL,
                [correlation_id] nvarchar(256) NULL,
                [before_json] nvarchar(max) NULL,
                [after_json] nvarchar(max) NULL,
                [changed_columns_json] nvarchar(max) NULL,
                CONSTRAINT [PK_record_history] PRIMARY KEY CLUSTERED ([occurred_at] ASC, [id] ASC)
            ) ON [ps_record_history_occurred_at]([occurred_at]);
            """,
            """
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_record_history_id' AND object_id = OBJECT_ID(N'[dbo].[record_history]'))
                CREATE NONCLUSTERED INDEX [ix_record_history_id] ON [dbo].[record_history]([id]);
            """,
            """
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_record_history_correlation_id' AND object_id = OBJECT_ID(N'[dbo].[record_history]'))
                CREATE NONCLUSTERED INDEX [ix_record_history_correlation_id] ON [dbo].[record_history]([correlation_id]);
            """,
            """
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_record_history_partition_entity_record_occurred_at_id' AND object_id = OBJECT_ID(N'[dbo].[record_history]'))
                CREATE NONCLUSTERED INDEX [ix_record_history_partition_entity_record_occurred_at_id]
                ON [dbo].[record_history]([partition_key], [entity_type], [record_key], [occurred_at] DESC, [id] DESC);
            """
        };

        commands.AddRange(BuildSqlServerEnsurePartitionScripts(options, utcNow));
        return commands;
    }

    private static IReadOnlyList<string> BuildSqlServerEnsurePartitionScripts(
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
        => ResolveMonthlyPartitionStarts(options, utcNow)
            .Select(startUtc => startUtc.AddMonths(1))
            .Distinct()
            .OrderBy(static x => x)
            .Select(BuildSqlServerEnsureSingleBoundaryScript)
            .ToArray();

    private static string BuildSqlServerEnsureSingleBoundaryScript(DateTimeOffset boundaryUtc)
        => string.Create(CultureInfo.InvariantCulture, $"""
            IF EXISTS (SELECT 1 FROM sys.partition_functions WHERE name = N'pf_record_history_occurred_at')
               AND NOT EXISTS (
                    SELECT 1
                    FROM sys.partition_range_values AS prv
                    INNER JOIN sys.partition_functions AS pf
                        ON pf.function_id = prv.function_id
                    WHERE pf.name = N'pf_record_history_occurred_at'
                      AND CONVERT(datetimeoffset, prv.value) = CONVERT(datetimeoffset, N'{boundaryUtc:yyyy-MM-ddTHH:mm:sszzz}')
               )
            BEGIN
                ALTER PARTITION SCHEME [ps_record_history_occurred_at] NEXT USED [PRIMARY];
                ALTER PARTITION FUNCTION [pf_record_history_occurred_at]()
                    SPLIT RANGE (N'{boundaryUtc:yyyy-MM-ddTHH:mm:sszzz}');
            END;
            """);

    private static IReadOnlyList<string> BuildOracleDropScripts()
        =>
        [
            """
            BEGIN
                EXECUTE IMMEDIATE 'DROP TABLE record_history CASCADE CONSTRAINTS PURGE';
            EXCEPTION
                WHEN OTHERS THEN
                    IF SQLCODE != -942 THEN
                        RAISE;
                    END IF;
            END;
            """
        ];

    private static IReadOnlyList<string> BuildSqlServerDropScripts()
        =>
        [
            """
            IF OBJECT_ID(N'[dbo].[record_history]', N'U') IS NOT NULL
                DROP TABLE [dbo].[record_history];
            """,
            """
            IF EXISTS (SELECT 1 FROM sys.partition_schemes WHERE name = N'ps_record_history_occurred_at')
                DROP PARTITION SCHEME [ps_record_history_occurred_at];
            """,
            """
            IF EXISTS (SELECT 1 FROM sys.partition_functions WHERE name = N'pf_record_history_occurred_at')
                DROP PARTITION FUNCTION [pf_record_history_occurred_at];
            """
        ];

    private static IReadOnlyList<DateTimeOffset> ResolveMonthlyPartitionStarts(
        RecordHistoryPartitioningOptions options,
        DateTimeOffset utcNow)
    {
        if (options.Granularity != RecordHistoryPartitioningGranularity.Monthly)
            throw new NotSupportedException($"Record history partitioning granularity '{options.Granularity}' is not supported.");

        var nowMonthStart = AlignToMonthStart(utcNow);
        var past = Math.Max(0, options.EnsurePastPartitions);
        var future = Math.Max(0, options.EnsureFuturePartitions);

        var starts = new List<DateTimeOffset>(past + future + 1);
        for (var offset = -past; offset <= future; offset++)
        {
            starts.Add(nowMonthStart.AddMonths(offset));
        }

        return starts;
    }

    private static DateTimeOffset AlignToMonthStart(DateTimeOffset value)
        => new(value.Year, value.Month, 1, 0, 0, 0, TimeSpan.Zero);

    private static string BuildPartitionName(DateTimeOffset partitionStartUtc)
        => string.Create(CultureInfo.InvariantCulture, $"record_history_{partitionStartUtc:yyyyMM}");
}
