using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261215194544_AddPluginStates : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "fily_plugin_reports",
            columns: table => new
            {
                instance = table.Column<string>(type: "text", nullable: false),
                reported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                states = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_plugin_reports", x => x.instance);
            });

        migrationBuilder.CreateTable(
            name: "fily_plugin_states",
            columns: table => new
            {
                plugin_id = table.Column<Guid>(type: "uuid", nullable: false),
                loaded = table.Column<bool>(type: "boolean", nullable: false),
                generation = table.Column<long>(type: "bigint", nullable: false),
                reload_generation = table.Column<long>(type: "bigint", nullable: false),
                changed_by = table.Column<string>(type: "text", nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_plugin_states", x => x.plugin_id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "fily_plugin_reports");

        migrationBuilder.DropTable(
            name: "fily_plugin_states");
    }
}
