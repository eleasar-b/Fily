using System.Collections.Concurrent;
using EByte.Fily.Contracts.Data.Provider;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.PluginData;

/// <summary>
/// Creates a collection's table, index columns and indexes on first use in this process. Index
/// columns are generated from the JSON, so the database fills them for old items and keeps them right
/// whoever writes. It keeps only table names and index lists, nothing of the plug-ins.
/// </summary>
internal sealed class PluginDataSchema
{
    /// <summary>The function that reads a timestamp from JSON text.</summary>
    public const string TimestampFunction = "fily_data_timestamp";

    private const long SchemaLockKey = 0x46696C7944617461; // "FilyData"

    private readonly NpgsqlDataSource _npgsqlDataSource;
    private readonly ConcurrentDictionary<string, Lazy<Task>> _ensured = new();

    /// <summary>Creates the schema keeper.</summary>
    /// <param name="npgsqlDataSource">The database.</param>
    public PluginDataSchema(NpgsqlDataSource npgsqlDataSource)
    {
        _npgsqlDataSource = npgsqlDataSource;
    }

    /// <summary>Makes sure a collection's table matches its declaration.</summary>
    /// <param name="pluginDataTable">The collection's table.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the table is ready.</returns>
    public async Task EnsureAsync(PluginDataTable pluginDataTable, CancellationToken cancellationToken)
    {
        var signature = pluginDataTable.Signature;
        var lazy = _ensured.GetOrAdd(signature, _ => new Lazy<Task>(() => CreateAsync(pluginDataTable)));
        try
        {
            await lazy.Value.WaitAsync(cancellationToken);
        }
        catch (Exception) when (lazy.Value.IsFaulted || lazy.Value.IsCanceled)
        {
            // The next call tries again.
            _ensured.TryRemove(new KeyValuePair<string, Lazy<Task>>(signature, lazy));
            throw;
        }
    }

    private async Task CreateAsync(PluginDataTable pluginDataTable)
    {
        await using var npgsqlConnection = await _npgsqlDataSource.OpenConnectionAsync();
        await using var npgsqlTransaction = await npgsqlConnection.BeginTransactionAsync();
        // Pods that start together would otherwise race on the same DDL.
        await ExecuteAsync(npgsqlConnection, $"select pg_advisory_xact_lock({SchemaLockKey})");
        // Casting text to timestamptz depends on the session's time zone only for text without an
        // offset; JSON from System.Text.Json always has one, so the function is immutable in practice.
        await ExecuteAsync(npgsqlConnection, $"""
            create or replace function {TimestampFunction}(text) returns timestamptz
            language sql immutable parallel safe as $$ select $1::timestamptz $$
            """);
        await ExecuteAsync(npgsqlConnection, $"""
            create table if not exists {pluginDataTable.Name} (
                key text collate "C" primary key,
                version bigint not null,
                body jsonb not null)
            """);

        var columnTypes = new Dictionary<string, string>();
        await using (var npgsqlCommand = new NpgsqlCommand(
            "select column_name, data_type from information_schema.columns where table_schema = current_schema() and table_name = $1", npgsqlConnection))
        {
            npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = pluginDataTable.Name });
            await using var npgsqlDataReader = await npgsqlCommand.ExecuteReaderAsync();
            while (await npgsqlDataReader.ReadAsync())
            {
                columnTypes[npgsqlDataReader.GetString(0)] = npgsqlDataReader.GetString(1);
            }
        }

        foreach (var dataIndexSchema in pluginDataTable.Schema.Indexes)
        {
            var column = PluginDataTable.GetColumn(dataIndexSchema);
            var columnType = PluginDataTable.GetColumnType(dataIndexSchema.Type);
            if (columnTypes.TryGetValue(column, out var existingType) && existingType != columnType)
            {
                // The index changed its type: the old column and its index go.
                await ExecuteAsync(npgsqlConnection, $"alter table {pluginDataTable.Name} drop column {column}");
            }

            // shortcut: columns of indexes a plug-in no longer declares stay; drop them once plug-ins can be uninstalled.
            var collation = dataIndexSchema.Type == DataFieldType.Text ? " collate \"C\"" : string.Empty;
            await ExecuteAsync(npgsqlConnection, $"""
                alter table {pluginDataTable.Name} add column if not exists {column} {columnType}{collation}
                generated always as ({PluginDataTable.GetColumnExpression(dataIndexSchema)}) stored
                """);
            await ExecuteAsync(npgsqlConnection, $"drop index if exists {pluginDataTable.GetIndexName(dataIndexSchema, !dataIndexSchema.IsUnique)}");
            await ExecuteAsync(npgsqlConnection, $"""
                create {(dataIndexSchema.IsUnique ? "unique " : string.Empty)}index if not exists {pluginDataTable.GetIndexName(dataIndexSchema, dataIndexSchema.IsUnique)}
                on {pluginDataTable.Name} ({column})
                """);
        }

        await npgsqlTransaction.CommitAsync();
    }

    private static async Task ExecuteAsync(NpgsqlConnection npgsqlConnection, string sql)
    {
        await using var npgsqlCommand = new NpgsqlCommand(sql, npgsqlConnection);
        await npgsqlCommand.ExecuteNonQueryAsync();
    }
}
