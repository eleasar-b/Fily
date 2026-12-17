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
        foreach (var sql in GetTableStatements(pluginDataTable))
        {
            await ExecuteAsync(npgsqlConnection, sql);
        }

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

        var indexNames = new HashSet<string>();
        await using (var npgsqlCommand = new NpgsqlCommand(
            "select indexname from pg_indexes where schemaname = current_schema() and tablename = $1", npgsqlConnection))
        {
            npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = pluginDataTable.Name });
            await using var npgsqlDataReader = await npgsqlCommand.ExecuteReaderAsync();
            while (await npgsqlDataReader.ReadAsync())
            {
                indexNames.Add(npgsqlDataReader.GetString(0));
            }
        }

        // DDL locks the table even when it changes nothing, so it runs only for what is missing:
        // every pod start would otherwise queue all queries on the table behind a long read.
        foreach (var dataIndexSchema in pluginDataTable.Schema.Indexes)
        {
            var column = PluginDataTable.GetColumn(dataIndexSchema);
            var columnType = PluginDataTable.GetColumnType(dataIndexSchema.Type);
            var hasColumn = columnTypes.TryGetValue(column, out var existingType);
            if (hasColumn && existingType != columnType)
            {
                // The index changed its type: the old column and its index go.
                await ExecuteAsync(npgsqlConnection, $"alter table {pluginDataTable.Name} drop column {column}");
                hasColumn = false;
                indexNames.Remove(pluginDataTable.GetIndexName(dataIndexSchema, isUnique: true));
                indexNames.Remove(pluginDataTable.GetIndexName(dataIndexSchema, isUnique: false));
            }

            // shortcut: columns of indexes a plug-in no longer declares stay; drop them once plug-ins can be uninstalled.
            if (!hasColumn)
            {
                var collation = dataIndexSchema.Type == DataFieldType.Text ? " collate \"C\"" : string.Empty;
                await ExecuteAsync(npgsqlConnection, $"""
                    alter table {pluginDataTable.Name} add column {column} {columnType}{collation}
                    generated always as ({PluginDataTable.GetColumnExpression(dataIndexSchema)}) stored
                    """);
            }

            var otherIndexName = pluginDataTable.GetIndexName(dataIndexSchema, !dataIndexSchema.IsUnique);
            if (indexNames.Contains(otherIndexName))
            {
                await ExecuteAsync(npgsqlConnection, $"drop index {otherIndexName}");
            }

            var indexName = pluginDataTable.GetIndexName(dataIndexSchema, dataIndexSchema.IsUnique);
            if (!indexNames.Contains(indexName))
            {
                await ExecuteAsync(npgsqlConnection, $"""
                    create {(dataIndexSchema.IsUnique ? "unique " : string.Empty)}index {indexName} on {pluginDataTable.Name} ({column})
                    """);
            }
        }

        await npgsqlTransaction.CommitAsync();
    }

    /// <summary>
    /// Returns the statements that create a collection's table with its index columns and indexes, and
    /// do nothing for parts that exist; a migration that moves data into a collection runs them first.
    /// </summary>
    /// <param name="pluginDataTable">The collection's table.</param>
    /// <returns>The statements, in order.</returns>
    public static IEnumerable<string> GetCreateStatements(PluginDataTable pluginDataTable)
    {
        return GetTableStatements(pluginDataTable)
            .Concat(pluginDataTable.Schema.Indexes.SelectMany(i => GetIndexStatements(pluginDataTable, i)));
    }

    private static IEnumerable<string> GetTableStatements(PluginDataTable pluginDataTable)
    {
        // Casting text to timestamptz depends on the session's time zone only for text without an
        // offset; JSON from System.Text.Json always has one, so the function is immutable in practice.
        // .NET has 100 ns ticks: cut them to microseconds like Npgsql does for parameters, because the
        // cast would round and an equal filter would then miss the item.
        yield return $$$"""
            create or replace function {{{TimestampFunction}}}(text) returns timestamptz
            language sql immutable parallel safe as $$ select regexp_replace($1, '(\.\d{6})\d+', '\1')::timestamptz $$
            """;
        yield return $"""
            create table if not exists {pluginDataTable.Name} (
                key text collate "C" primary key,
                version bigint not null,
                body jsonb not null)
            """;
    }

    private static IEnumerable<string> GetIndexStatements(PluginDataTable pluginDataTable, DataIndexSchema dataIndexSchema)
    {
        var column = PluginDataTable.GetColumn(dataIndexSchema);
        var collation = dataIndexSchema.Type == DataFieldType.Text ? " collate \"C\"" : string.Empty;
        yield return $"""
            alter table {pluginDataTable.Name} add column if not exists {column} {PluginDataTable.GetColumnType(dataIndexSchema.Type)}{collation}
            generated always as ({PluginDataTable.GetColumnExpression(dataIndexSchema)}) stored
            """;
        yield return $"""
            create {(dataIndexSchema.IsUnique ? "unique " : string.Empty)}index if not exists {pluginDataTable.GetIndexName(dataIndexSchema, dataIndexSchema.IsUnique)}
            on {pluginDataTable.Name} ({column})
            """;
    }

    private static async Task ExecuteAsync(NpgsqlConnection npgsqlConnection, string sql)
    {
        await using var npgsqlCommand = new NpgsqlCommand(sql, npgsqlConnection);
        await npgsqlCommand.ExecuteNonQueryAsync();
    }
}
