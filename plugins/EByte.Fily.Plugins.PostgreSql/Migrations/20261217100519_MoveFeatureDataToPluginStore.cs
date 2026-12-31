using System;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Plugins.PostgreSql.PluginData;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EByte.Fily.Plugins.PostgreSql.Migrations;

/// <summary>
/// Moves the share links and the saved settings into the plug-in data store of the plug-ins that own
/// them (Files and Settings), as the JSON those plug-ins write; their own tables go.
/// </summary>
public partial class _20261217100519_MoveFeatureDataToPluginStore : Migration
{
    // Must match ShareLinkData in the files plug-in and SettingsData in the settings plug-in.
    private static readonly PluginDataTable _shareLinks = new(new DataCollectionSchema(
        "EByte.Fily.Files", "links", [new DataIndexSchema("nodeId", DataFieldType.Uuid, true), new DataIndexSchema("createdBy", DataFieldType.Uuid, false)]));

    private static readonly PluginDataTable _settings = new(new DataCollectionSchema("EByte.Fily.Settings", "settings", []));

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var sql in PluginDataSchema.GetCreateStatements(_shareLinks).Concat(PluginDataSchema.GetCreateStatements(_settings)))
        {
            migrationBuilder.Sql(sql);
        }

        migrationBuilder.Sql($"""
            insert into {_shareLinks.Name} (key, version, body)
            select token, 1, jsonb_build_object(
                'nodeId', node_id, 'token', token, 'createdBy', created_by, 'created', created,
                'expires', expires, 'passwordHash', password_hash)
            from fily_share_links
            """);
        // One item holds every value; its version continues the old save counter, which pods compare.
        migrationBuilder.Sql($"""
            insert into {_settings.Name} (key, version, body)
            select 'current', v.version, jsonb_build_object('values', coalesce(
                (select jsonb_agg(jsonb_build_object(
                    'key', s.key, 'value', s.value, 'isSecret', s.is_secret, 'updatedBy', s.updated_by, 'updatedAt', s.updated_at) order by s.key)
                 from fily_settings s),
                '[]'::jsonb))
            from fily_settings_version v
            where v.id = 1 and v.version > 0
            """);

        migrationBuilder.DropTable(
            name: "fily_settings");

        migrationBuilder.DropTable(
            name: "fily_settings_version");

        migrationBuilder.DropTable(
            name: "fily_share_links");
    }

    /// <inheritdoc />
    /// <remarks>Brings the old tables back empty: the moved data stays in the plug-in data store.</remarks>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "fily_settings",
            columns: table => new
            {
                key = table.Column<string>(type: "text", nullable: false),
                is_secret = table.Column<bool>(type: "boolean", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by = table.Column<string>(type: "text", nullable: false),
                value = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_settings", x => x.key);
            });

        migrationBuilder.CreateTable(
            name: "fily_settings_version",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                version = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_fily_settings_version", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "fily_share_links",
            columns: table => new
            {
                node_id = table.Column<Guid>(type: "uuid", nullable: false),
                created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                expires = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                password_hash = table.Column<string>(type: "text", nullable: true),
                token = table.Column<string>(type: "text", nullable: false)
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

        migrationBuilder.InsertData(
            table: "fily_settings_version",
            columns: new[] { "id", "version" },
            values: new object[] { 1, 0L });

        migrationBuilder.CreateIndex(
            name: "IX_fily_share_links_token",
            table: "fily_share_links",
            column: "token",
            unique: true);
    }
}
