using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Neza.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformUserMembershipFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "platform_user_id",
                table: "users",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "platform_users",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    primary_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    normalized_primary_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    phone_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    default_tenant_id = table.Column<long>(type: "bigint", nullable: true),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    last_signed_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_platform_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenant_memberships",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false),
                    platform_user_id = table.Column<long>(type: "bigint", nullable: false),
                    tenant_user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    is_owner = table.Column<bool>(type: "boolean", nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_memberships", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenant_role_assignments",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false),
                    tenant_membership_id = table.Column<long>(type: "bigint", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false),
                    platform_user_id = table.Column<long>(type: "bigint", nullable: false),
                    role_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    normalized_role_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_role_assignments", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_role_assignments_tenant_memberships_tenant_membershi~",
                        column: x => x.tenant_membership_id,
                        principalTable: "tenant_memberships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_users_platform_user_id",
                table: "users",
                column: "platform_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_platform_users_default_tenant_id",
                table: "platform_users",
                column: "default_tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_platform_users_normalized_primary_email",
                table: "platform_users",
                column: "normalized_primary_email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_platform_users_normalized_user_name",
                table: "platform_users",
                column: "normalized_user_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_platform_user_id",
                table: "tenant_memberships",
                column: "platform_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_tenant_id_is_owner",
                table: "tenant_memberships",
                columns: new[] { "tenant_id", "is_owner" });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_tenant_id_platform_user_id",
                table: "tenant_memberships",
                columns: new[] { "tenant_id", "platform_user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_tenant_id_status",
                table: "tenant_memberships",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_tenant_id_tenant_user_id",
                table: "tenant_memberships",
                columns: new[] { "tenant_id", "tenant_user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_role_assignments_tenant_id_platform_user_id",
                table: "tenant_role_assignments",
                columns: new[] { "tenant_id", "platform_user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_role_assignments_tenant_membership_id_normalized_rol~",
                table: "tenant_role_assignments",
                columns: new[] { "tenant_membership_id", "normalized_role_name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "platform_users");

            migrationBuilder.DropTable(
                name: "tenant_role_assignments");

            migrationBuilder.DropTable(
                name: "tenant_memberships");

            migrationBuilder.DropIndex(
                name: "IX_users_platform_user_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "platform_user_id",
                table: "users");
        }
    }
}
