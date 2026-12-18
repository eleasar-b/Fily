using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Messaging;

/// <summary>
/// Sends small events to every pod of the deployment, such as "the settings changed" or "drop this
/// cache entry". Plug-ins take it in their constructor; if several plug-ins implement it, the setting
/// <c>Fily:Roles:Fily:EventBus</c> picks one.
/// </summary>
/// <remarks>
/// <para>
/// <b>Delivery is at most once.</b> An event reaches the subscribers on every pod that is connected
/// to the bus when it is published, the publishing pod included. A pod that is not connected at that
/// moment (its connection broke, or it is still starting) may never get it: the bus keeps no events
/// for later. A consumer whose state depends on events therefore also calls
/// <see cref="SubscribeConnected"/> and reloads its state there, for example by comparing a version
/// number it keeps in the database. The usual order is: subscribe to the topic, subscribe to the
/// connected signal, then load the state.
/// </para>
/// <para>
/// <b>Events are notices, not data.</b> A payload is JSON of at most
/// <see cref="EventBusRules.MaxPayloadBytes"/> bytes; send an id or a version and let subscribers load
/// the rest from the store that holds it.
/// </para>
/// <para>
/// <b>Not part of any transaction.</b> An event goes out when <see cref="PublishAsync"/> runs, whatever
/// database transaction the caller has open. Publish after your change has been committed, so that
/// subscribers who reload find it; an event published before a rollback is not taken back.
/// </para>
/// <para>
/// <b>Order.</b> Events that one pod publishes one after another (each awaited) on one topic arrive in
/// that order. There is no order across topics or across pods. On each pod, handlers run one at a time
/// in the order the events arrived: keep them short and hand long work to a background task.
/// </para>
/// <para>
/// <b>Unloading.</b> A subscription made by a plug-in ends when that plug-in is unloaded, so the bus
/// never keeps it alive. Dispose subscriptions you no longer need anyway.
/// </para>
/// </remarks>
[FilyRole("Fily.EventBus", "Event bus", RoleCardinality.ExactlyOne, Description = "Sends small events to every instance.")]
public interface IEventBus
{
    /// <summary>Sends an event to the subscribers of its topic on every connected pod.</summary>
    /// <param name="topic">The topic: lowercase tokens of <c>a-z</c>, <c>0-9</c> and <c>-</c>, separated by dots, such as <c>settings.changed</c>. Start it with your plug-in's name.</param>
    /// <param name="payload">The event's data as JSON text, at most <see cref="EventBusRules.MaxPayloadBytes"/> bytes in UTF-8.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the bus has taken the event; it does not wait for subscribers.</returns>
    /// <exception cref="ArgumentException">The topic or the payload breaks <see cref="EventBusRules"/>.</exception>
    /// <remarks>Fails when the bus cannot be reached; the caller decides whether to try again.</remarks>
    Task PublishAsync(string topic, string payload, CancellationToken cancellationToken);

    /// <summary>Calls <paramref name="handler"/> for every event on <paramref name="topic"/> until the subscription is disposed.</summary>
    /// <param name="topic">The topic, exactly as published; there are no wildcards.</param>
    /// <param name="handler">Called with the event and a token that is canceled when the bus stops. Its exceptions are logged and do not end the subscription.</param>
    /// <returns>The subscription; dispose it to end it.</returns>
    /// <exception cref="ArgumentException">The topic breaks <see cref="EventBusRules"/>.</exception>
    IDisposable Subscribe(string topic, Func<EventMessage, CancellationToken, Task> handler);

    /// <summary>
    /// Calls <paramref name="handler"/> every time the bus has connected after a time without a
    /// connection, in which events for this pod may have been lost. The first connection after start
    /// counts too, if the handler was added before it. Handlers run in the same queue as event handlers,
    /// after every event received before the connection broke.
    /// </summary>
    /// <param name="handler">Reloads the state that events keep up to date. Called with a token that is canceled when the bus stops.</param>
    /// <returns>The subscription; dispose it to end it.</returns>
    IDisposable SubscribeConnected(Func<CancellationToken, Task> handler);
}
