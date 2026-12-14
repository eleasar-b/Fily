namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A subscription of <see cref="InMemoryEventBus"/>.</summary>
internal sealed class InMemoryEventSubscription : IDisposable
{
    private Action? _remove;

    /// <summary>Creates the subscription.</summary>
    /// <param name="remove">Ends it.</param>
    public InMemoryEventSubscription(Action remove)
    {
        _remove = remove;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _remove, null)?.Invoke();
    }
}
