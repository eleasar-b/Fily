using EByte.Fily.Contracts.Messaging;

namespace EByte.Fily.TestPlugins.EventEcho;

/// <summary>Takes the event bus in its constructor, as role services must be taken, and answers the events.</summary>
/// <param name="eventBus">The event bus.</param>
internal sealed class EventEchoResponder(IEventBus eventBus)
{
    /// <summary>Subscribes; the subscriptions are dropped on purpose: unloading the plug-in must end them.</summary>
    public void Start()
    {
        _ = eventBus.Subscribe(EventEchoPlugin.Topic, async (eventMessage, cancellationToken) =>
        {
            await eventBus.PublishAsync(EventEchoPlugin.ReplyTopic, eventMessage.Payload, cancellationToken);
        });
        _ = eventBus.SubscribeConnected(cancellationToken =>
        {
            return Task.CompletedTask;
        });
    }
}
