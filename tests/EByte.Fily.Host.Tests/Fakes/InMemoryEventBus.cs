using EByte.Fily.Contracts.Messaging;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>An event bus within one process, for tests; it runs the handlers before publishing returns.</summary>
internal sealed class InMemoryEventBus : IEventBus
{
    private readonly Lock _lock = new();
    private readonly List<(string? Topic, Func<EventMessage?, CancellationToken, Task> Handler)> _subscriptions = [];

    /// <summary>Gets the number of subscriptions that have not ended.</summary>
    public int SubscriptionCount
    {
        get
        {
            lock (_lock)
            {
                return _subscriptions.Count;
            }
        }
    }

    public async Task PublishAsync(string topic, string payload, CancellationToken cancellationToken)
    {
        EventBusRules.ThrowIfInvalidTopic(topic);
        EventBusRules.ThrowIfInvalidPayload(payload);
        await RaiseAsync(topic, new EventMessage(topic, payload), cancellationToken);
    }

    public IDisposable Subscribe(string topic, Func<EventMessage, CancellationToken, Task> handler)
    {
        EventBusRules.ThrowIfInvalidTopic(topic);
        return Add(topic, (eventMessage, cancellationToken) =>
        {
            return handler(eventMessage!, cancellationToken);
        });
    }

    public IDisposable SubscribeConnected(Func<CancellationToken, Task> handler)
    {
        return Add(null, (_, cancellationToken) =>
        {
            return handler(cancellationToken);
        });
    }

    /// <summary>Runs the connected handlers, as a bus does after its connection came back.</summary>
    /// <returns>A task that completes when they have run.</returns>
    public Task RaiseConnectedAsync()
    {
        return RaiseAsync(null, null, CancellationToken.None);
    }

    private async Task RaiseAsync(string? topic, EventMessage? eventMessage, CancellationToken cancellationToken)
    {
        List<Func<EventMessage?, CancellationToken, Task>> handlers;
        lock (_lock)
        {
            handlers = [.. _subscriptions.Where(s => s.Topic == topic).Select(s => s.Handler)];
        }

        foreach (var handler in handlers)
        {
            await handler(eventMessage, cancellationToken);
        }
    }

    private InMemoryEventSubscription Add(string? topic, Func<EventMessage?, CancellationToken, Task> handler)
    {
        var entry = (topic, handler);
        lock (_lock)
        {
            _subscriptions.Add(entry);
        }

        return new InMemoryEventSubscription(() =>
        {
            lock (_lock)
            {
                _subscriptions.Remove(entry);
            }
        });
    }
}
