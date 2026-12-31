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
        migrationBuilder.Sql("update fily_users set sign_in_plugin_key = 'EByte.Fily.SignIn.Oidc', last_active = created;");

        migrationBuilder.CreateIndex(
            name: "IX_fily_users_sign_in_plugin_key_external_id",
            table: "fily_users",
            columns: new[] { "sign_in_plugin_key", "external_id" },
            unique: true);

        migrationBuilder.CreateTable(
            name: "fily_user_sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_active = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                client = table.Column<string>(type: "text", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_user_sessions", x => x.id);
                table.ForeignKey(
                    name: "FK_fily_user_sessions_fily_users_user_id",
                    column: x => x.user_id,
                    principalTable: "fily_users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_fily_user_sessions_last_active",
            table: "fily_user_sessions",
            column: "last_active");

        migrationBuilder.CreateIndex(
            name: "IX_fily_user_sessions_user_id",
            table: "fily_user_sessions",
            column: "user_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "fily_user_sessions");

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
