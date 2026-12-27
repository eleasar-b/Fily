namespace EByte.Fily.Contracts.Messaging;

/// <summary>
/// Tells the open browser tabs of accounts, on every pod, that something changed. The host provides it;
/// plug-ins inject it.
/// </summary>
/// <remarks>
/// An event is a hint, not data: it carries only its name, and the tab loads what changed through the
/// normal API. Delivery is at most once, but a tab always loads its state after it (re)connects, so a
/// lost event shows up then. Raise it after the change has been saved.
/// </remarks>
public interface IClientEvents
{
    /// <summary>
    /// The event that the storage an account uses, or its quota, has changed; raise it for the owner of the files.
    /// It also makes the host warn the owner when their storage is almost full.
    /// </summary>
    const string StorageChanged = "storage-changed";

    /// <summary>
    /// Raises an event in the tabs of accounts; the shell dispatches it on <c>window</c> as
    /// <c>fily:{eventName}</c>. A failure of the event bus is logged and not thrown, and there is no
    /// cancellation: the change the event tells about has already happened.
    /// </summary>
    /// <param name="userIds">The accounts' ids.</param>
    /// <param name="eventName">The event's name, valid as a topic of <see cref="IEventBus"/>, such as <see cref="StorageChanged"/>.</param>
    /// <returns>A task that completes when the event is on its way.</returns>
    /// <exception cref="ArgumentException">The name breaks <see cref="EventBusRules"/>.</exception>
    Task RaiseAsync(IReadOnlyCollection<Guid> userIds, string eventName);
}
