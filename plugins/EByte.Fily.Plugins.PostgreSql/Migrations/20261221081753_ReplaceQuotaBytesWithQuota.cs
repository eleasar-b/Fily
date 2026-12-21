using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261221081753_ReplaceQuotaBytesWithQuota : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The old column used -1 for no limit; start everyone on the default quota instead of carrying that over.
        migrationBuilder.DropColumn(
            name: "quota_bytes",
            table: "fily_users");

        migrationBuilder.AddColumn<long>(
            name: "quota_bytes",
            table: "fily_users",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<short>(
            name: "quota_kind",
            table: "fily_users",
            type: "smallint",
            nullable: false,
            defaultValue: (short)0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "quota_kind",
            table: "fily_users");
    }
}
