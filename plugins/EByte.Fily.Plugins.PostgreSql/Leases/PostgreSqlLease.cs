using EByte.Fily.Contracts.Coordination;

namespace EByte.Fily.Plugins.PostgreSql.Leases;

/// <summary>A lock held through <see cref="PostgreSqlLeaseProvider"/>; disposing it frees the lock.</summary>
internal sealed class PostgreSqlLease : ILease
{
    private readonly PostgreSqlLeaseProvider _postgreSqlLeaseProvider;
    private readonly long _key;
    private int _disposed;

    /// <summary>Creates the lease.</summary>
    /// <param name="postgreSqlLeaseProvider">The provider that holds the lock.</param>
    /// <param name="key">The lock's key.</param>
    /// <param name="lost">Canceled when the connection that holds the lock breaks.</param>
    public PostgreSqlLease(PostgreSqlLeaseProvider postgreSqlLeaseProvider, long key, CancellationToken lost)
    {
        _postgreSqlLeaseProvider = postgreSqlLeaseProvider;
        _key = key;
        Lost = lost;
    }

    /// <inheritdoc />
    public CancellationToken Lost { get; }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            await _postgreSqlLeaseProvider.ReleaseAsync(_key, this);
        }
    }
}
