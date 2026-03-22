using System;
using Cephalon.Core.Contracts;
using Cephalon.Core.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Neza.Api.Migrations.NezaHistoryDb
{
    /// <inheritdoc />
    public partial class AddRecordHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var provider = RecordHistoryPartitioningSql.ResolveProviderKind(ActiveProvider);
            var partitionScripts = RecordHistoryPartitioningSql.BuildCreateScripts(
                provider,
                new RecordHistoryPartitioningOptions(),
                DateTimeOffset.UtcNow);

            if (partitionScripts.Count > 0)
            {
                foreach (var script in partitionScripts)
                {
                    migrationBuilder.Sql(script);
                }

                return;
            }

            migrationBuilder.CreateTable(
                name: "record_history",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    entity_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    entity_type = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    object_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    record_key = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    partition_key = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    tenant_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    actor_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    before_json = table.Column<string>(type: "text", nullable: true),
                    after_json = table.Column<string>(type: "text", nullable: true),
                    changed_columns_json = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_record_history", x => new { x.occurred_at, x.id });
                });

            migrationBuilder.CreateIndex(
                name: "ix_record_history_correlation_id",
                table: "record_history",
                column: "correlation_id");

            migrationBuilder.CreateIndex(
                name: "ix_record_history_id",
                table: "record_history",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_record_history_partition_entity_record_occurred_at_id",
                table: "record_history",
                columns: new[] { "partition_key", "entity_type", "record_key", "occurred_at", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            var provider = RecordHistoryPartitioningSql.ResolveProviderKind(ActiveProvider);
            var dropScripts = RecordHistoryPartitioningSql.BuildDropScripts(provider);
            if (dropScripts.Count > 0)
            {
                foreach (var script in dropScripts)
                {
                    migrationBuilder.Sql(script);
                }

                return;
            }

            migrationBuilder.DropTable(
                name: "record_history");
        }
    }
}
