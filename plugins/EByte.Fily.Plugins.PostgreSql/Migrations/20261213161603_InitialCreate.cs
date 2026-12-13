using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261213161603_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "fily_nodes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                kind = table.Column<short>(type: "smallint", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                size = table.Column<long>(type: "bigint", nullable: false),
                blob_id = table.Column<string>(type: "text", nullable: true),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_nodes", x => x.id);
                table.ForeignKey(
                    name: "FK_fily_nodes_fily_nodes_parent_id",
                    column: x => x.parent_id,
                    principalTable: "fily_nodes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "fily_upload_sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                length = table.Column<long>(type: "bigint", nullable: false),
                blob_upload_id = table.Column<string>(type: "text", nullable: false),
                metadata = table.Column<string>(type: "text", nullable: false),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_upload_sessions", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_fily_nodes_single_root",
            table: "fily_nodes",
            column: "parent_id",
            unique: true,
            filter: "parent_id is null")
            .Annotation("Npgsql:NullsDistinct", false);

        // Names are unique per folder regardless of case; EF Core cannot model an expression index.
        migrationBuilder.Sql("create unique index ix_fily_nodes_parent_name on fily_nodes (parent_id, lower(name));");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "fily_nodes");

        migrationBuilder.DropTable(
            name: "fily_upload_sessions");
    }
}
