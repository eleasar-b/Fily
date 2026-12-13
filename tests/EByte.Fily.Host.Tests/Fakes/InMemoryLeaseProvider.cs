using System.Collections.Concurrent;
using EByte.Fily.Contracts.Coordination;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>Leases in memory, for tests.</summary>
internal sealed class InMemoryLeaseProvider : ILeaseProvider
{
    private readonly ConcurrentDictionary<string, InMemoryLease> _leases = new();

    public Task<IAsyncDisposable?> TryAcquireAsync(string name, CancellationToken cancellationToken)
    {
        var inMemoryLease = new InMemoryLease(this, name);
        return Task.FromResult<IAsyncDisposable?>(_leases.TryAdd(name, inMemoryLease) ? inMemoryLease : null);
    }

    /// <summary>Ends a lease.</summary>
    /// <param name="name">The lease's name.</param>
    public void Release(string name)
    {
        _leases.TryRemove(name, out _);
    }
}
