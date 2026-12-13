using EByte.Fily.Contracts.Metadata;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.Metadata;

/// <summary>The file tree and the unfinished uploads in PostgreSQL tables.</summary>
internal sealed class PostgreSqlMetadataStore : IMetadataStore
{
    private const string NodeColumns = "id, parent_id, kind, name, size, blob_id, created, modified";
    private const string InsertNodeSql = $"insert into fily_nodes ({NodeColumns}) values ($1, $2, $3, $4, $5, $6, $7, $8) on conflict do nothing";

    private readonly NpgsqlDataSource _npgsqlDataSource;

    /// <summary>Creates the store.</summary>
    /// <param name="npgsqlDataSource">The database.</param>
    public PostgreSqlMetadataStore(NpgsqlDataSource npgsqlDataSource)
    {
        _npgsqlDataSource = npgsqlDataSource;
    }

    /// <inheritdoc />
    public async Task<Node> GetOrCreateRootAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        await using (var insertCommand = _npgsqlDataSource.CreateCommand(InsertNodeSql))
        {
            AddNodeParameters(insertCommand, new Node(Guid.NewGuid(), null, NodeKind.Folder, string.Empty, 0, null, now, now));
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var nodes = await QueryNodesAsync($"select {NodeColumns} from fily_nodes where parent_id is null", null, cancellationToken);
        return nodes.Single();
    }

    /// <inheritdoc />
    public async Task<Node?> GetNodeAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        var nodes = await QueryNodesAsync($"select {NodeColumns} from fily_nodes where id = $1", nodeId, cancellationToken);
        return nodes.SingleOrDefault();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Node>> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken)
    {
        return await QueryNodesAsync($"select {NodeColumns} from fily_nodes where parent_id = $1", parentId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryAddNodeAsync(Node node, CancellationToken cancellationToken)
    {
        await using var npgsqlCommand = _npgsqlDataSource.CreateCommand(InsertNodeSql);
        AddNodeParameters(npgsqlCommand, node);
        return await npgsqlCommand.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    /// <inheritdoc />
    public async Task AddUploadSessionAsync(UploadSession uploadSession, CancellationToken cancellationToken)
    {
        await using var npgsqlCommand = _npgsqlDataSource.CreateCommand(
            "insert into fily_upload_sessions (id, parent_id, file_name, length, blob_upload_id, metadata, created) values ($1, $2, $3, $4, $5, $6, $7)");
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSession.Id });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSession.ParentId });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSession.FileName });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSession.Length });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSession.BlobUploadId });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSession.Metadata });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSession.Created });
        await npgsqlCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<UploadSession?> GetUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken)
    {
        await using var npgsqlCommand = _npgsqlDataSource.CreateCommand(
            "select id, parent_id, file_name, length, blob_upload_id, metadata, created from fily_upload_sessions where id = $1");
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSessionId });
        await using var npgsqlDataReader = await npgsqlCommand.ExecuteReaderAsync(cancellationToken);
        if (!await npgsqlDataReader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new UploadSession(
            npgsqlDataReader.GetGuid(0),
            npgsqlDataReader.GetGuid(1),
            npgsqlDataReader.GetString(2),
            npgsqlDataReader.GetInt64(3),
            npgsqlDataReader.GetString(4),
            npgsqlDataReader.GetString(5),
            npgsqlDataReader.GetFieldValue<DateTimeOffset>(6));
    }

    /// <inheritdoc />
    public async Task RemoveUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken)
    {
        await using var npgsqlCommand = _npgsqlDataSource.CreateCommand("delete from fily_upload_sessions where id = $1");
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSessionId });
        await npgsqlCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryCompleteUploadAsync(Guid uploadSessionId, Node fileNode, CancellationToken cancellationToken)
    {
        await using var npgsqlConnection = await _npgsqlDataSource.OpenConnectionAsync(cancellationToken);
        await using var npgsqlTransaction = await npgsqlConnection.BeginTransactionAsync(cancellationToken);
        await using (var insertCommand = new NpgsqlCommand(InsertNodeSql, npgsqlConnection, npgsqlTransaction))
        {
            AddNodeParameters(insertCommand, fileNode);
            if (await insertCommand.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                return false;
            }
        }

        await using (var deleteCommand = new NpgsqlCommand("delete from fily_upload_sessions where id = $1", npgsqlConnection, npgsqlTransaction))
        {
            deleteCommand.Parameters.Add(new NpgsqlParameter { Value = uploadSessionId });
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await npgsqlTransaction.CommitAsync(cancellationToken);
        return true;
    }

    private static void AddNodeParameters(NpgsqlCommand npgsqlCommand, Node node)
    {
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = node.Id });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = (object?)node.ParentId ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Uuid });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = (short)node.Kind });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = node.Name });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = node.Size });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = (object?)node.BlobId ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Text });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = node.Created });
        npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = node.Modified });
    }

    private async Task<List<Node>> QueryNodesAsync(string sql, Guid? id, CancellationToken cancellationToken)
    {
        await using var npgsqlCommand = _npgsqlDataSource.CreateCommand(sql);
        if (id is not null)
        {
            npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = id.Value });
        }

        await using var npgsqlDataReader = await npgsqlCommand.ExecuteReaderAsync(cancellationToken);
        var nodes = new List<Node>();
        while (await npgsqlDataReader.ReadAsync(cancellationToken))
        {
            nodes.Add(new Node(
                npgsqlDataReader.GetGuid(0),
                await npgsqlDataReader.IsDBNullAsync(1, cancellationToken) ? null : npgsqlDataReader.GetGuid(1),
                (NodeKind)npgsqlDataReader.GetInt16(2),
                npgsqlDataReader.GetString(3),
                npgsqlDataReader.GetInt64(4),
                await npgsqlDataReader.IsDBNullAsync(5, cancellationToken) ? null : npgsqlDataReader.GetString(5),
                npgsqlDataReader.GetFieldValue<DateTimeOffset>(6),
                npgsqlDataReader.GetFieldValue<DateTimeOffset>(7)));
        }

        return nodes;
    }
}
