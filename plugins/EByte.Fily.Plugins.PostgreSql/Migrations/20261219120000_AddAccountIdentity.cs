using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261219120000_AddAccountIdentity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_fily_users_issuer_subject",
            table: "fily_users");

        migrationBuilder.DropColumn(
            name: "issuer",
            table: "fily_users");

        migrationBuilder.RenameColumn(
            name: "subject",
            table: "fily_users",
            newName: "external_id");

        migrationBuilder.AddColumn<string>(
            name: "sign_in_plugin_key",
            table: "fily_users",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "last_active",
            table: "fily_users",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        // Every account so far came from the OpenID Connect plug-in, with the subject as its id there.
        migrationBuilder.Sql("update fily_users set sign_in_plugin_key = 'Fily.Oidc', last_active = created;");

        migrationBuilder.CreateIndex(
            name: "IX_fily_users_sign_in_plugin_key_external_id",
            table: "fily_users",
            columns: new[] { "sign_in_plugin_key", "external_id" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_fily_users_sign_in_plugin_key_external_id",
            table: "fily_users");

        migrationBuilder.DropColumn(
            name: "last_active",
            table: "fily_users");

        migrationBuilder.DropColumn(
            name: "sign_in_plugin_key",
            table: "fily_users");

        migrationBuilder.RenameColumn(
            name: "external_id",
            table: "fily_users",
            newName: "subject");

        migrationBuilder.AddColumn<string>(
            name: "issuer",
            table: "fily_users",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateIndex(
            name: "IX_fily_users_issuer_subject",
            table: "fily_users",
            columns: new[] { "issuer", "subject" },
            unique: true);
    }
}
