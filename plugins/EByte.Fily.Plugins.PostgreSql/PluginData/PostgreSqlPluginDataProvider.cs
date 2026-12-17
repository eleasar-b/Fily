using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;
using Npgsql;
using NpgsqlTypes;

namespace EByte.Fily.Plugins.PostgreSql.PluginData;

/// <summary>Keeps every plug-in's own data in PostgreSQL, one table per collection.</summary>
internal sealed class PostgreSqlPluginDataProvider : IPluginDataProvider
{
    private const string UniqueViolation = "23505";

    private readonly NpgsqlDataSource _npgsqlDataSource;
    private readonly PluginDataSchema _pluginDataSchema;

    /// <summary>Creates the provider.</summary>
    /// <param name="npgsqlDataSource">The database.</param>
    public PostgreSqlPluginDataProvider(NpgsqlDataSource npgsqlDataSource)
    {
        _npgsqlDataSource = npgsqlDataSource;
        _pluginDataSchema = new PluginDataSchema(npgsqlDataSource);
    }

    /// <inheritdoc />
    public async Task<StoredData?> GetAsync(DataCollectionSchema collection, string key, CancellationToken cancellationToken)
    {
        var pluginDataTable = await OpenTableAsync(collection, cancellationToken);
        await using var npgsqlCommand = _npgsqlDataSource.CreateCommand($"select version, body::text from {pluginDataTable.Name} where key = $1");
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = key });
        await using var npgsqlDataReader = await npgsqlCommand.ExecuteReaderAsync(cancellationToken);
        return await npgsqlDataReader.ReadAsync(cancellationToken)
            ? new StoredData(key, npgsqlDataReader.GetInt64(0), npgsqlDataReader.GetString(1))
            : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<long>> WriteAsync(IReadOnlyList<DataWrite> writes, CancellationToken cancellationToken)
    {
        var tables = new Dictionary<DataCollectionSchema, PluginDataTable>();
        foreach (var dataWrite in writes)
        {
            tables.TryAdd(dataWrite.Collection, await OpenTableAsync(dataWrite.Collection, cancellationToken));
        }

        await using var npgsqlConnection = await _npgsqlDataSource.OpenConnectionAsync(cancellationToken);
        await using var npgsqlTransaction = await npgsqlConnection.BeginTransactionAsync(cancellationToken);
        var versions = new List<long>();
        try
        {
            foreach (var dataWrite in writes)
            {
                versions.Add(await WriteAsync(npgsqlConnection, tables[dataWrite.Collection], dataWrite, cancellationToken));
            }
        }
        catch (PostgresException ex) when (ex.SqlState == UniqueViolation)
        {
            throw new DataConflictException("Another item already has this value in a unique index.", ex);
        }

        await npgsqlTransaction.CommitAsync(cancellationToken);
        return versions;
    }

    /// <inheritdoc />
    public async Task<StoredDataPage> QueryAsync(DataCollectionSchema collection, DataQueryRequest dataQueryRequest, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dataQueryRequest.Take, 1, nameof(dataQueryRequest));
        var pluginDataTable = await OpenTableAsync(collection, cancellationToken);
        var pluginDataSqlBuilder = CreateFilters(pluginDataTable, dataQueryRequest.Filters);
        var orderIndex = dataQueryRequest.OrderBy is null ? null : pluginDataTable.GetIndex(dataQueryRequest.OrderBy);
        var orderColumn = orderIndex is null ? null : PluginDataTable.GetColumn(orderIndex);
        if (dataQueryRequest.After is not null)
        {
            var dataFieldType = orderIndex?.Type ?? DataFieldType.Text;
            pluginDataSqlBuilder.AddCursor(PluginDataCursor.Decode(dataQueryRequest.After, dataQueryRequest, dataFieldType), orderColumn, dataFieldType);
        }

        var orderBy = orderColumn is null ? "key" : $"{orderColumn} {(dataQueryRequest.Descending ? "desc" : "asc")} nulls last, key";
        var sql = $"select key, version, body::text, {orderColumn ?? "null"} from {pluginDataTable.Name}{pluginDataSqlBuilder.Where} order by {orderBy} limit {dataQueryRequest.Take + 1}";
        await using var npgsqlCommand = _npgsqlDataSource.CreateCommand(sql);
        npgsqlCommand.Parameters.AddRange(pluginDataSqlBuilder.Parameters.ToArray());
        await using var npgsqlDataReader = await npgsqlCommand.ExecuteReaderAsync(cancellationToken);
        var items = new List<StoredData>();
        string? lastValue = null;
        var hasMore = false;
        while (await npgsqlDataReader.ReadAsync(cancellationToken))
        {
            if (items.Count == dataQueryRequest.Take)
            {
                hasMore = true;
                break;
            }

            items.Add(new StoredData(npgsqlDataReader.GetString(0), npgsqlDataReader.GetInt64(1), npgsqlDataReader.GetString(2)));
            lastValue = PluginDataCursor.FormatValue(npgsqlDataReader.GetValue(3));
        }

        var nextCursor = hasMore
            ? new PluginDataCursor(dataQueryRequest.OrderBy, dataQueryRequest.Descending, items[^1].Key, lastValue).Encode()
            : null;
        return new StoredDataPage(items, nextCursor);
    }

    /// <inheritdoc />
    public async Task<long> CountAsync(DataCollectionSchema collection, IReadOnlyList<DataFilter> filters, CancellationToken cancellationToken)
    {
        var pluginDataTable = await OpenTableAsync(collection, cancellationToken);
        var pluginDataSqlBuilder = CreateFilters(pluginDataTable, filters);
        await using var npgsqlCommand = _npgsqlDataSource.CreateCommand($"select count(*) from {pluginDataTable.Name}{pluginDataSqlBuilder.Where}");
        npgsqlCommand.Parameters.AddRange(pluginDataSqlBuilder.Parameters.ToArray());
        return (long)(await npgsqlCommand.ExecuteScalarAsync(cancellationToken))!;
    }

    private static PluginDataSqlBuilder CreateFilters(PluginDataTable pluginDataTable, IReadOnlyList<DataFilter> filters)
    {
        var pluginDataSqlBuilder = new PluginDataSqlBuilder(pluginDataTable);
        foreach (var dataFilter in filters)
        {
            pluginDataSqlBuilder.AddFilter(dataFilter);
        }

        return pluginDataSqlBuilder;
    }

    private static async Task<long> WriteAsync(NpgsqlConnection npgsqlConnection, PluginDataTable pluginDataTable, DataWrite dataWrite, CancellationToken cancellationToken)
    {
        var table = pluginDataTable.Name;
        var sql = (dataWrite.Json, dataWrite.ExpectedVersion) switch
        {
            (null, null) => $"delete from {table} where key = $1 returning version",
            (null, _) => $"delete from {table} where key = $1 and version = $3 returning version",
            (_, null) => $"""
                insert into {table} (key, version, body) values ($1, 1, $2)
                on conflict (key) do update set version = {table}.version + 1, body = excluded.body returning version
                """,
            (_, 0) => $"insert into {table} (key, version, body) values ($1, 1, $2) on conflict (key) do nothing returning version",
            _ => $"update {table} set version = version + 1, body = $2 where key = $1 and version = $3 returning version",
        };
        await using var npgsqlCommand = new NpgsqlCommand(sql, npgsqlConnection);
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = dataWrite.Key });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = (object?)dataWrite.Json ?? DBNull.Value });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bigint, Value = (object?)dataWrite.ExpectedVersion ?? DBNull.Value });
        var version = await npgsqlCommand.ExecuteScalarAsync(cancellationToken);
        if (version is long newVersion)
        {
            return newVersion;
        }

        return dataWrite.ExpectedVersion is null
            ? 0
            : throw new DataConflictException(dataWrite.ExpectedVersion == 0
                ? $"The collection '{pluginDataTable.Schema.Name}' already has an item '{dataWrite.Key}'."
                : $"The item '{dataWrite.Key}' of the collection '{pluginDataTable.Schema.Name}' is gone or no longer at version {dataWrite.ExpectedVersion}.");
    }

    private async Task<PluginDataTable> OpenTableAsync(DataCollectionSchema collection, CancellationToken cancellationToken)
    {
        var pluginDataTable = new PluginDataTable(collection);
        await _pluginDataSchema.EnsureAsync(pluginDataTable, cancellationToken);
        return pluginDataTable;
    }
}
