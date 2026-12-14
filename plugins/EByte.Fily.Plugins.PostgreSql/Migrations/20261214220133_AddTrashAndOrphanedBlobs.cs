using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261214220133_AddTrashAndOrphanedBlobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_fily_nodes_fily_nodes_parent_id",
            table: "fily_nodes");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "trashed",
            table: "fily_nodes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "trashed_by",
            table: "fily_nodes",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "fily_orphaned_blobs",
            columns: table => new
            {
                blob_id = table.Column<string>(type: "text", nullable: false),
                orphaned = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_orphaned_blobs", x => x.blob_id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_fily_nodes_blob_id",
            table: "fily_nodes",
            column: "blob_id");

        migrationBuilder.CreateIndex(
            name: "IX_fily_nodes_trashed",
            table: "fily_nodes",
            column: "trashed",
            filter: "trashed is not null");

        migrationBuilder.CreateIndex(
            name: "IX_fily_orphaned_blobs_orphaned",
            table: "fily_orphaned_blobs",
            column: "orphaned");

        migrationBuilder.AddForeignKey(
            name: "FK_fily_nodes_fily_nodes_parent_id",
            table: "fily_nodes",
            column: "parent_id",
            principalTable: "fily_nodes",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        // A node in the trash frees its name in its folder.
        migrationBuilder.Sql("drop index ix_fily_nodes_parent_name;");
        migrationBuilder.Sql("create unique index ix_fily_nodes_parent_name on fily_nodes (parent_id, lower(name)) where trashed is null;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("delete from fily_nodes where trashed is not null;");
        migrationBuilder.Sql("drop index ix_fily_nodes_parent_name;");
        migrationBuilder.Sql("create unique index ix_fily_nodes_parent_name on fily_nodes (parent_id, lower(name));");

        migrationBuilder.DropForeignKey(
            name: "FK_fily_nodes_fily_nodes_parent_id",
            table: "fily_nodes");

        migrationBuilder.DropTable(
            name: "fily_orphaned_blobs");

        migrationBuilder.DropIndex(
            name: "IX_fily_nodes_blob_id",
            table: "fily_nodes");

        migrationBuilder.DropIndex(
            name: "IX_fily_nodes_trashed",
            table: "fily_nodes");

        migrationBuilder.DropColumn(
            name: "trashed",
            table: "fily_nodes");

        migrationBuilder.DropColumn(
            name: "trashed_by",
            table: "fily_nodes");

        migrationBuilder.AddForeignKey(
            name: "FK_fily_nodes_fily_nodes_parent_id",
            table: "fily_nodes",
            column: "parent_id",
            principalTable: "fily_nodes",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }
}
