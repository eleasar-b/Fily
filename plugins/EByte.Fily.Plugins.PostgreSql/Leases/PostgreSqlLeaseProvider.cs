using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using EByte.Fily.Contracts.Coordination;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.Leases;

/// <summary>
/// Leases as PostgreSQL session advisory locks, all held on one connection per pod, so many open
/// uploads do not use up the database's connections. Closing the connection, or the death of the
/// pod, ends the session and so frees every lock of the pod.
/// </summary>
internal sealed class PostgreSqlLeaseProvider : ILeaseProvider, IDisposable, IAsyncDisposable
{
    private readonly NpgsqlDataSource _npgsqlDataSource;

    // One command at a time on the shared connection.
    private readonly SemaphoreSlim _semaphoreSlim = new(1, 1);

    // Session locks are re-entrant within a session: this keeps two holders on this pod apart, and
    // makes sure a stale lease never frees the lock of a newer holder.
    private readonly Dictionary<long, PostgreSqlLease> _holders = [];
    private NpgsqlConnection? _npgsqlConnection;

    /// <summary>Creates the provider.</summary>
    /// <param name="connectionString">The PostgreSQL connection string; pooling is turned off for the lock connection.</param>
    public PostgreSqlLeaseProvider(string connectionString)
    {
        var npgsqlConnectionStringBuilder = new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false };
        _npgsqlDataSource = NpgsqlDataSource.Create(npgsqlConnectionStringBuilder);
    }

    /// <inheritdoc />
    public async Task<IAsyncDisposable?> TryAcquireAsync(string name, CancellationToken cancellationToken)
    {
        var key = LockKey(name);
        await _semaphoreSlim.WaitAsync(cancellationToken);
        try
        {
            if (_holders.ContainsKey(key))
            {
                return null;
            }

            if (!(bool)(await ExecuteAsync("select pg_try_advisory_lock($1)", key, cancellationToken))!)
            {
                return null;
            }

            var postgreSqlLease = new PostgreSqlLease(this, key);
            _holders.Add(key, postgreSqlLease);
            return postgreSqlLease;
        }
        finally
        {
            _semaphoreSlim.Release();
        }
    }

    /// <summary>Frees a lock, if <paramref name="postgreSqlLease"/> still holds it.</summary>
    /// <param name="key">The lock's key.</param>
    /// <param name="postgreSqlLease">The lease that frees it.</param>
    /// <returns>A task that completes when the lock is free.</returns>
    public async Task ReleaseAsync(long key, PostgreSqlLease postgreSqlLease)
    {
        await _semaphoreSlim.WaitAsync(CancellationToken.None);
        try
        {
            if (_holders.TryGetValue(key, out var holder) && holder == postgreSqlLease)
            {
                _holders.Remove(key);
                await ExecuteAsync("select pg_advisory_unlock($1)", key, CancellationToken.None);
            }
        }
        finally
        {
            _semaphoreSlim.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _npgsqlConnection?.Dispose();
        _npgsqlDataSource.Dispose();
        _semaphoreSlim.Dispose();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_npgsqlConnection is not null)
        {
            await _npgsqlConnection.DisposeAsync();
        }

        await _npgsqlDataSource.DisposeAsync();
        _semaphoreSlim.Dispose();
    }

    private async Task<object?> ExecuteAsync(string sql, long key, CancellationToken cancellationToken)
    {
        try
        {
            if (_npgsqlConnection is null)
            {
                _npgsqlConnection = await _npgsqlDataSource.OpenConnectionAsync(cancellationToken);
            }

            await using var npgsqlCommand = new NpgsqlCommand(sql, _npgsqlConnection);
            npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = key });
            return await npgsqlCommand.ExecuteScalarAsync(cancellationToken);
        }
        catch (NpgsqlException)
        {
            // shortcut: a broken connection frees all locks of this pod on the server, but holders here
            // are not told and may keep writing; add a lost-lease signal before running uploads at scale.
            if (_npgsqlConnection is not null)
            {
                await _npgsqlConnection.DisposeAsync();
                _npgsqlConnection = null;
            }

            _holders.Clear();
            throw;
        }
    }

    private static long LockKey(string name)
    {
        return BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
    }
}
