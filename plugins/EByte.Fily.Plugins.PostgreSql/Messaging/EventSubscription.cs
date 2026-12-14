using EByte.Fily.Contracts.Messaging;

namespace EByte.Fily.Plugins.PostgreSql.Messaging;

/// <summary>A subscription to a topic, or to the connected signal, of <see cref="PostgreSqlEventBus"/>.</summary>
internal sealed class EventSubscription : IDisposable
{
    private readonly PostgreSqlEventBus _postgreSqlEventBus;

    // Dropped on dispose: the bus's dispatcher may still hold this object for a moment, but then
    // no longer the subscriber's handler and with it the subscriber's plug-in.
    private Func<EventMessage?, CancellationToken, Task>? _handler;

    /// <summary>Creates the subscription.</summary>
    /// <param name="postgreSqlEventBus">The bus to leave on dispose.</param>
    /// <param name="topic">The topic, or <see langword="null"/> for the connected signal.</param>
    /// <param name="handler">The handler; it gets <see langword="null"/> for the connected signal.</param>
    public EventSubscription(PostgreSqlEventBus postgreSqlEventBus, string? topic, Func<EventMessage?, CancellationToken, Task> handler)
    {
        _postgreSqlEventBus = postgreSqlEventBus;
        Topic = topic;
        _handler = handler;
    }

    /// <summary>Gets the topic, or <see langword="null"/> for the connected signal.</summary>
    public string? Topic { get; }

    /// <summary>Runs the handler, unless the subscription has ended.</summary>
    /// <param name="eventMessage">The event, or <see langword="null"/> for the connected signal.</param>
    /// <param name="cancellationToken">Canceled when the bus stops.</param>
    /// <returns>The handler's task.</returns>
    public Task InvokeAsync(EventMessage? eventMessage, CancellationToken cancellationToken)
    {
        return Volatile.Read(ref _handler)?.Invoke(eventMessage, cancellationToken) ?? Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _handler, null) is not null)
        {
            _postgreSqlEventBus.Remove(this);
        }
    }
}
