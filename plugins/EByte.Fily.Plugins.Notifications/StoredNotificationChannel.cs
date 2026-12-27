using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Notifications;
using EByte.Fily.Plugins.Notifications.Storage;

namespace EByte.Fily.Plugins.Notifications;

/// <summary>Stores notifications for the people they are for.</summary>
public sealed class StoredNotificationChannel : INotificationChannel
{
    private readonly NotificationStore _notificationStore;

    /// <summary>Creates the channel.</summary>
    /// <param name="notificationStore">The stored notifications.</param>
    public StoredNotificationChannel(NotificationStore notificationStore)
    {
        _notificationStore = notificationStore;
    }

    /// <inheritdoc />
    public Task SendAsync(Notification notification, IReadOnlyCollection<UserAccount> recipients)
    {
        return _notificationStore.AddAsync(notification, [.. recipients.Select(u => u.Id)]);
    }
}
