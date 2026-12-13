namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A lease of <see cref="InMemoryLeaseProvider"/>.</summary>
internal sealed class InMemoryLease : IAsyncDisposable
{
    private readonly InMemoryLeaseProvider _inMemoryLeaseProvider;
    private readonly string _name;

    public InMemoryLease(InMemoryLeaseProvider inMemoryLeaseProvider, string name)
    {
        _inMemoryLeaseProvider = inMemoryLeaseProvider;
        _name = name;
    }

    public ValueTask DisposeAsync()
    {
        _inMemoryLeaseProvider.Release(_name);
        return ValueTask.CompletedTask;
    }
}
