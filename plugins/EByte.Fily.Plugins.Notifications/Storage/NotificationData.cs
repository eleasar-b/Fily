using EByte.Fily.Contracts.Data;

namespace EByte.Fily.Plugins.Notifications.Storage;

/// <summary>The notifications in the plug-in's data store.</summary>
internal static class NotificationData
{
    /// <summary>The notifications of all people, keyed by id.</summary>
    public static readonly DataCollection<StoredNotification> Notifications = new("notifications", n => n.Id);

    /// <summary>The person's account id.</summary>
    public static readonly DataIndex<StoredNotification, Guid> UserId = Notifications.AddIndex<Guid>("userId");

    /// <summary>When it was created.</summary>
    public static readonly DataIndex<StoredNotification, DateTimeOffset> Created = Notifications.AddIndex<DateTimeOffset>("created");

    /// <summary>Whether the person has read it.</summary>
    public static readonly DataIndex<StoredNotification, bool> IsRead = Notifications.AddIndex<bool>("isRead");
}
