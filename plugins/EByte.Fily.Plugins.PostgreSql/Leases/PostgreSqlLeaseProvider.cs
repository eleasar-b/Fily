using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using EByte.Fily.Contracts.Coordination;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.Leases;

/// <summary>
/// Leases as PostgreSQL session advisory locks. Each lease holds its own connection without
/// pooling: closing it, or the death of the pod, ends the session and so frees the lock.
/// </summary>
internal sealed class PostgreSqlLeaseProvider : ILeaseProvider, IDisposable
{
    private readonly NpgsqlDataSource _npgsqlDataSource;

    /// <summary>Creates the provider.</summary>
    /// <param name="connectionString">The PostgreSQL connection string; pooling is turned off for leases.</param>
    public PostgreSqlLeaseProvider(string connectionString)
    {
        var npgsqlConnectionStringBuilder = new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false };
        _npgsqlDataSource = NpgsqlDataSource.Create(npgsqlConnectionStringBuilder);
    }

    /// <inheritdoc />
    public async Task<IAsyncDisposable?> TryAcquireAsync(string name, CancellationToken cancellationToken)
    {
        var npgsqlConnection = await _npgsqlDataSource.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var npgsqlCommand = new NpgsqlCommand("select pg_try_advisory_lock($1)", npgsqlConnection);
            npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = LockKey(name) });
            if ((bool)(await npgsqlCommand.ExecuteScalarAsync(cancellationToken))!)
            {
                return npgsqlConnection;
            }
        }
        catch
        {
            await npgsqlConnection.DisposeAsync();
            throw;
        }

        await npgsqlConnection.DisposeAsync();
        return null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _npgsqlDataSource.Dispose();
    }

    private static long LockKey(string name)
    {
        return BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
    }
}
