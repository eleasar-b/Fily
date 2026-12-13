using System.Buffers.Binary;
using System.Data;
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
/// <remarks>
/// A keepalive query and TCP keepalives notice a dead connection within about 15 seconds and then
/// cancel <see cref="ILease.Lost"/> of every lease on it. PostgreSQL must take longer to drop a
/// silent client (tcp_keepalives_idle, _interval and _count; the Helm chart's database uses 10, 5
/// and 3), so a holder stops writing before another pod can take its lease.
/// shortcut: tested for a session the server ends and for killed pods, not for a network partition
/// (unacknowledged data can delay detection beyond the server's limit); add a partition test before
/// production.
/// </remarks>
internal sealed class PostgreSqlLeaseProvider : ILeaseProvider, IDisposable, IAsyncDisposable
{
    private readonly NpgsqlDataSource _npgsqlDataSource;

    // One command at a time on the shared connection.
    private readonly SemaphoreSlim _semaphoreSlim = new(1, 1);

    // Session locks are re-entrant within a session: this keeps two holders on this pod apart, and
    // makes sure a stale lease never frees the lock of a newer holder.
    private readonly Dictionary<long, PostgreSqlLease> _holders = [];
    private NpgsqlConnection? _npgsqlConnection;

    // Canceled when the current connection breaks; every lease taken on it carries its token.
    private CancellationTokenSource _connectionLost = new();

    /// <summary>Creates the provider.</summary>
    /// <param name="connectionString">The PostgreSQL connection string; pooling is turned off for the lock connection.</param>
    public PostgreSqlLeaseProvider(string connectionString)
    {
        var npgsqlConnectionStringBuilder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Pooling = false,
            KeepAlive = 5,
            TcpKeepAlive = true,
            TcpKeepAliveTime = 5,
            TcpKeepAliveInterval = 1,
        };
        _npgsqlDataSource = NpgsqlDataSource.Create(npgsqlConnectionStringBuilder);
    }

    /// <inheritdoc />
    public async Task<ILease?> TryAcquireAsync(string name, CancellationToken cancellationToken)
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

            var postgreSqlLease = new PostgreSqlLease(this, key, _connectionLost.Token);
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
        _connectionLost.Dispose();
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
        _connectionLost.Dispose();
        _semaphoreSlim.Dispose();
    }

    private async Task<object?> ExecuteAsync(string sql, long key, CancellationToken cancellationToken)
    {
        try
        {
            if (_npgsqlConnection is { State: not ConnectionState.Open })
            {
                // It broke while idle; its leases were told when it did.
                await ResetAsync();
            }

            if (_npgsqlConnection is null)
            {
                _npgsqlConnection = await _npgsqlDataSource.OpenConnectionAsync(cancellationToken);
                var connectionLost = _connectionLost;
                _npgsqlConnection.StateChange += (_, e) =>
                {
                    if (e.CurrentState != ConnectionState.Open)
                    {
                        connectionLost.Cancel();
                    }
                };
            }

            await using var npgsqlCommand = new NpgsqlCommand(sql, _npgsqlConnection);
            npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = key });
            return await npgsqlCommand.ExecuteScalarAsync(cancellationToken);
        }
        catch (NpgsqlException)
        {
            await ResetAsync();
            throw;
        }
    }

    // A broken connection lost every lock of this pod on the server: tell the holders, start over.
    private async Task ResetAsync()
    {
        await _connectionLost.CancelAsync();
        _connectionLost = new CancellationTokenSource();
        if (_npgsqlConnection is not null)
        {
            await _npgsqlConnection.DisposeAsync();
            _npgsqlConnection = null;
        }

        _holders.Clear();
    }

    private static long LockKey(string name)
    {
        return BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
    }
}
