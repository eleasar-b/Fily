using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261214113005_AddUsersAndGrants : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_fily_nodes_single_root",
            table: "fily_nodes");

        migrationBuilder.AddColumn<Guid>(
            name: "created_by",
            table: "fily_upload_sessions",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<Guid>(
            name: "owner_id",
            table: "fily_upload_sessions",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        // Unfinished uploads from before accounts have no uploader, so nobody could resume them.
        migrationBuilder.Sql("delete from fily_upload_sessions;");

        // Existing nodes get the empty owner; the first account that opens its files adopts them.
        migrationBuilder.AddColumn<Guid>(
            name: "owner_id",
            table: "fily_nodes",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateTable(
            name: "fily_grants",
            columns: table => new
            {
                node_id = table.Column<Guid>(type: "uuid", nullable: false),
                principal_kind = table.Column<short>(type: "smallint", nullable: false),
                principal_id = table.Column<string>(type: "text", nullable: false),
                access_level = table.Column<short>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_grants", x => new { x.node_id, x.principal_kind, x.principal_id });
                table.ForeignKey(
                    name: "FK_fily_grants_fily_nodes_node_id",
                    column: x => x.node_id,
                    principalTable: "fily_nodes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "fily_users",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                issuer = table.Column<string>(type: "text", nullable: false),
                subject = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                email = table.Column<string>(type: "text", nullable: true),
                groups = table.Column<string[]>(type: "text[]", nullable: false),
                is_admin = table.Column<bool>(type: "boolean", nullable: false),
                is_disabled = table.Column<bool>(type: "boolean", nullable: false),
                quota_bytes = table.Column<long>(type: "bigint", nullable: true),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_users", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_fily_upload_sessions_owner_id",
            table: "fily_upload_sessions",
            column: "owner_id");

        migrationBuilder.CreateIndex(
            name: "ix_fily_nodes_home",
            table: "fily_nodes",
            column: "owner_id",
            unique: true,
            filter: "parent_id is null");

        migrationBuilder.CreateIndex(
            name: "ix_fily_nodes_owner",
            table: "fily_nodes",
            column: "owner_id");

        migrationBuilder.CreateIndex(
            name: "IX_fily_nodes_parent_id",
            table: "fily_nodes",
            column: "parent_id");

        migrationBuilder.CreateIndex(
            name: "IX_fily_grants_principal_kind_principal_id",
            table: "fily_grants",
            columns: new[] { "principal_kind", "principal_id" });

        migrationBuilder.CreateIndex(
            name: "IX_fily_users_issuer_subject",
            table: "fily_users",
            columns: new[] { "issuer", "subject" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "fily_grants");

        migrationBuilder.DropTable(
            name: "fily_users");

        migrationBuilder.DropIndex(
            name: "IX_fily_upload_sessions_owner_id",
            table: "fily_upload_sessions");

        migrationBuilder.DropIndex(
            name: "ix_fily_nodes_home",
            table: "fily_nodes");

        migrationBuilder.DropIndex(
            name: "ix_fily_nodes_owner",
            table: "fily_nodes");

        migrationBuilder.DropIndex(
            name: "IX_fily_nodes_parent_id",
            table: "fily_nodes");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "fily_upload_sessions");

        migrationBuilder.DropColumn(
            name: "owner_id",
            table: "fily_upload_sessions");

        migrationBuilder.DropColumn(
            name: "owner_id",
            table: "fily_nodes");

        migrationBuilder.CreateIndex(
            name: "ix_fily_nodes_single_root",
            table: "fily_nodes",
            column: "parent_id",
            unique: true,
            filter: "parent_id is null")
            .Annotation("Npgsql:NullsDistinct", false);
    }
}
