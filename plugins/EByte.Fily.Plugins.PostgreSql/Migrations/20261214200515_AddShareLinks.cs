using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261214200515_AddShareLinks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "fily_share_links",
            columns: table => new
            {
                node_id = table.Column<Guid>(type: "uuid", nullable: false),
                token = table.Column<string>(type: "text", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                password_hash = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_share_links", x => x.node_id);
                table.ForeignKey(
                    name: "FK_fily_share_links_fily_nodes_node_id",
                    column: x => x.node_id,
                    principalTable: "fily_nodes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_fily_share_links_token",
            table: "fily_share_links",
            column: "token",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "fily_share_links");
    }
}
