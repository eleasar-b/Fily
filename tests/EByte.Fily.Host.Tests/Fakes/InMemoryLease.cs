using EByte.Fily.Contracts.Coordination;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A lease of <see cref="InMemoryLeaseProvider"/>.</summary>
internal sealed class InMemoryLease : ILease
{
    private readonly InMemoryLeaseProvider _inMemoryLeaseProvider;
    private readonly string _name;
    private readonly CancellationTokenSource _lost = new();

    public InMemoryLease(InMemoryLeaseProvider inMemoryLeaseProvider, string name)
    {
        _inMemoryLeaseProvider = inMemoryLeaseProvider;
        _name = name;
    }

    public CancellationToken Lost => _lost.Token;

    /// <summary>Ends the lease as a broken connection would, so a test can see what the holder does.</summary>
    public void Lose()
    {
        _inMemoryLeaseProvider.Release(_name, this);
        _lost.Cancel();
    }

    public ValueTask DisposeAsync()
    {
        _inMemoryLeaseProvider.Release(_name, this);
        return ValueTask.CompletedTask;
    }
}
