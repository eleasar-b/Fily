using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Notifications;

/// <summary>
/// A way to bring notifications to people, such as the list in the web UI or email. Any plug-in may register
/// one; every notification goes to all of them.
/// </summary>
[FilyRole("Fily.NotificationChannel", "Notification channel", RoleCardinality.Any, Description = "Brings notifications to people.")]
public interface INotificationChannel
{
    /// <summary>
    /// Takes a notification. The action that caused it waits for this, so hand slow work, such as sending
    /// email, to a queue. A failure is logged and stops neither the action nor the other channels.
    /// </summary>
    /// <param name="notification">The notification.</param>
    /// <param name="recipients">The people who get it; never empty.</param>
    /// <returns>A task that completes when the channel has taken it.</returns>
    Task SendAsync(Notification notification, IReadOnlyCollection<UserAccount> recipients);
}
