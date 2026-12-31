using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// The PostgreSQL migration that moves share links and saved settings from their own tables into the
/// plug-in data store keeps the data: links still open, settings keep their values and version.
/// </summary>
public sealed class PluginDataMigrationTests : IDisposable
{
    private const string MigrationId = "20261217100519_MoveFeatureDataToPluginStore";

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;
    private readonly string _databaseName = "fily_migration_" + Guid.NewGuid().ToString("N");

    /// <summary>Data in the old tables is in the plug-ins' collections after the migration ran.</summary>
    [PostgreSqlFact]
    public async Task MovesShareLinksAndSettings()
    {
        var connectionString = await CreateDatabaseAsync();
        Guid folderId;
        await using (var firstPod = Pod(connectionString))
        {
            using var ada = firstPod.CreateClient();
            folderId = (await TusTestClient.CreateFolderInRootAsync(ada, "Shared")).Id;
        }

        // Put the database back to the state before the migration, with data in the old tables.
        await using (var npgsqlConnection = new NpgsqlConnection(connectionString))
        {
            await npgsqlConnection.OpenAsync();
            Guid accountId;
            await using (var npgsqlCommand = new NpgsqlCommand($"select owner_id from fily_nodes where id = '{folderId}'", npgsqlConnection))
            {
                accountId = (Guid)(await npgsqlCommand.ExecuteScalarAsync())!;
            }

            await ExecuteAsync(npgsqlConnection, $"""
                drop table fily_data_ebyte_fily_files__links;
                drop table fily_data_ebyte_fily_settings__settings;
                delete from "__EFMigrationsHistory" where "MigrationId" = '{MigrationId}';
                create table fily_share_links (node_id uuid primary key references fily_nodes (id) on delete cascade, token text not null unique,
                    created_by uuid not null, created timestamptz not null, expires timestamptz, password_hash text);
                create table fily_settings (key text primary key, value text not null, is_secret boolean not null, updated_by text not null, updated_at timestamptz not null);
                create table fily_settings_version (id integer primary key, version bigint not null);
                insert into fily_share_links values ('{folderId}', 'old-token', '{accountId}', '2026-12-14 20:00:00+00', '2099-01-01 00:00:00+00', null);
                insert into fily_settings values ('Fily:SettingsProbe:Greeting', 'Moved', false, 'root', '2026-12-15 10:00:00+00');
                insert into fily_settings_version values (1, 7);
                """);
        }

        await using var secondPod = Pod(connectionString);
        using var visitor = secondPod.CreateClient();
        visitor.DefaultRequestHeaders.Add(Fakes.TestAuthenticationHandler.AnonymousHeader, "1");
        using var owner = secondPod.CreateClient();

        var share = await visitor.GetFromJsonAsync<JsonElement>("/api/ebyte.fily.files/public/old-token");
        Assert.Equal("Shared", share.GetProperty("node").GetProperty("name").GetString());
        var link = await owner.GetFromJsonAsync<JsonElement>($"/api/ebyte.fily.files/{folderId}/link");
        Assert.Equal("/s/old-token", link.GetProperty("path").GetString());
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 20, 0, 0, TimeSpan.Zero), link.GetProperty("created").GetDateTimeOffset());

        await using (var npgsqlConnection = new NpgsqlConnection(connectionString))
        {
            await npgsqlConnection.OpenAsync();
            await using var npgsqlCommand = new NpgsqlCommand("select version, body::text from fily_data_ebyte_fily_settings__settings where key = 'current'", npgsqlConnection);
            await using var npgsqlDataReader = await npgsqlCommand.ExecuteReaderAsync();
            Assert.True(await npgsqlDataReader.ReadAsync());
            Assert.Equal(7, npgsqlDataReader.GetInt64(0));
            var value = Assert.Single(JsonDocument.Parse(npgsqlDataReader.GetString(1)).RootElement.GetProperty("values").EnumerateArray());
            Assert.Equal("Moved", value.GetProperty("value").GetString());
            Assert.Equal("root", value.GetProperty("updatedBy").GetString());
        }

        using var missing = await visitor.GetAsync("/api/ebyte.fily.files/public/no-such-token");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        NpgsqlConnection.ClearAllPools();
        using var npgsqlConnection = new NpgsqlConnection(PostgreSqlFactAttribute.ConnectionString);
        npgsqlConnection.Open();
        using var npgsqlCommand = new NpgsqlCommand($"drop database if exists {_databaseName} with (force)", npgsqlConnection);
        npgsqlCommand.ExecuteNonQuery();
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static async Task ExecuteAsync(NpgsqlConnection npgsqlConnection, string sql)
    {
        await using var npgsqlCommand = new NpgsqlCommand(sql, npgsqlConnection);
        await npgsqlCommand.ExecuteNonQueryAsync();
    }

    private async Task<string> CreateDatabaseAsync()
    {
        await using (var npgsqlConnection = new NpgsqlConnection(PostgreSqlFactAttribute.ConnectionString))
        {
            await npgsqlConnection.OpenAsync();
            await ExecuteAsync(npgsqlConnection, $"create database {_databaseName}");
        }

        return new NpgsqlConnectionStringBuilder(PostgreSqlFactAttribute.ConnectionString) { Database = _databaseName }.ConnectionString;
    }

    private FilyTestServer Pod(string connectionString)
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, Guid.NewGuid().ToString("N")), TestPlugins.PostgreSql, TestPlugins.Files, TestPlugins.Settings);
        var settings = new Dictionary<string, string> { ["Fily:PostgreSql:ConnectionString"] = connectionString };
        return new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: true);
    }
}
