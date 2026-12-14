using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261214193214_AddUploadLastActivity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "last_activity",
            table: "fily_upload_sessions",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.Sql("update fily_upload_sessions set last_activity = created;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "last_activity",
            table: "fily_upload_sessions");
    }
}
