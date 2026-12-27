using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Contracts.Notifications;

/// <summary>
/// Notifies people through every <see cref="INotificationChannel"/>; without one it does nothing. The host
/// provides it; plug-ins inject it.
/// </summary>
public interface INotifier
{
    /// <summary>
    /// Notifies a person, or the members of a group who have signed in before. Disabled accounts and the person
    /// who caused it get nothing. A failure is logged and not thrown, and there is no cancellation: what the
    /// notification tells about has already happened.
    /// </summary>
    /// <param name="principalKind">Whether <paramref name="principalId"/> is a person or a group.</param>
    /// <param name="principalId">The person's account id or the group's name.</param>
    /// <param name="actorId">The account of the person who caused it; <see langword="null"/> if nobody did.</param>
    /// <param name="notification">The notification.</param>
    /// <returns>A task that completes when every channel has taken it.</returns>
    Task NotifyAsync(PrincipalKind principalKind, string principalId, Guid? actorId, Notification notification);
}
