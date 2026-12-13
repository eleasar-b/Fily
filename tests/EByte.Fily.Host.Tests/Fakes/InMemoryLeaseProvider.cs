using System.Collections.Concurrent;
using EByte.Fily.Contracts.Coordination;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>Leases in memory, for tests.</summary>
internal sealed class InMemoryLeaseProvider : ILeaseProvider
{
    private readonly ConcurrentDictionary<string, InMemoryLease> _leases = new();

    public Task<ILease?> TryAcquireAsync(string name, CancellationToken cancellationToken)
    {
        var inMemoryLease = new InMemoryLease(this, name);
        return Task.FromResult<ILease?>(_leases.TryAdd(name, inMemoryLease) ? inMemoryLease : null);
    }

    /// <summary>Finds the current holder of a lease.</summary>
    /// <param name="name">The lease's name.</param>
    /// <returns>The lease, or <see langword="null"/> if nobody holds it.</returns>
    public InMemoryLease? Find(string name)
    {
        return _leases.GetValueOrDefault(name);
    }

    /// <summary>Ends a lease, if <paramref name="inMemoryLease"/> still holds it.</summary>
    /// <param name="name">The lease's name.</param>
    /// <param name="inMemoryLease">The lease that ends.</param>
    public void Release(string name, InMemoryLease inMemoryLease)
    {
        _leases.TryRemove(new KeyValuePair<string, InMemoryLease>(name, inMemoryLease));
    }
}
