using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql;

/// <summary>Creates the tables if they do not exist yet.</summary>
internal static class PostgreSqlSchema
{
    // Pods start at the same time: the lock keeps them from creating the tables twice.
    // shortcut: no migrations yet; add a versioned migration runner before the first schema change.
    private const string CreateSql = """
        select pg_advisory_xact_lock(7046791221402653001);
        create table if not exists fily_nodes (
            id uuid primary key,
            parent_id uuid references fily_nodes (id),
            kind smallint not null,
            name text not null,
            size bigint not null,
            blob_id text,
            created timestamptz not null,
            modified timestamptz not null);
        create unique index if not exists fily_nodes_parent_name on fily_nodes (parent_id, lower(name));
        create unique index if not exists fily_nodes_single_root on fily_nodes ((parent_id is null)) where parent_id is null;
        create table if not exists fily_upload_sessions (
            id uuid primary key,
            parent_id uuid not null references fily_nodes (id),
            file_name text not null,
            length bigint not null,
            blob_upload_id text not null,
            metadata text not null,
            created timestamptz not null);
        """;

    /// <summary>Creates the tables and indexes.</summary>
    /// <param name="npgsqlDataSource">The database.</param>
    public static void Create(NpgsqlDataSource npgsqlDataSource)
    {
        using var npgsqlConnection = npgsqlDataSource.OpenConnection();
        using var npgsqlTransaction = npgsqlConnection.BeginTransaction();
        using var npgsqlCommand = new NpgsqlCommand(CreateSql, npgsqlConnection, npgsqlTransaction);
        npgsqlCommand.ExecuteNonQuery();
        npgsqlTransaction.Commit();
    }
}
