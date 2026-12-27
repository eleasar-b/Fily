using System.Text.Json;
using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Notifications;

namespace EByte.Fily.Plugins.Notifications.Storage;

/// <summary>Reads and writes notifications, and tells people's open tabs when theirs change.</summary>
public sealed class NotificationStore
{
    /// <summary>The event that a person's notifications changed.</summary>
    public const string ChangedEvent = "notifications-changed";

    private const int DeleteBatchSize = 100;

    private readonly IPluginDataStore _pluginDataStore;
    private readonly IClientEvents _clientEvents;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the store.</summary>
    /// <param name="pluginDataStore">The plug-in's data store.</param>
    /// <param name="clientEvents">Tells people's open tabs.</param>
    /// <param name="timeProvider">The clock.</param>
    public NotificationStore(IPluginDataStore pluginDataStore, IClientEvents clientEvents, TimeProvider timeProvider)
    {
        _pluginDataStore = pluginDataStore;
        _clientEvents = clientEvents;
        _timeProvider = timeProvider;
    }

    private IPluginDataCollection<StoredNotification> Notifications => _pluginDataStore.Collection(NotificationData.Notifications);

    /// <summary>Stores a notification for people; it replaces their older one with the same key.</summary>
    /// <param name="notification">The notification.</param>
    /// <param name="userIds">The people's account ids.</param>
    /// <returns>A task that completes when it is stored.</returns>
    public async Task AddAsync(Notification notification, IReadOnlyCollection<Guid> userIds)
    {
        var parameters = notification.Parameters.ToDictionary(p => p.Name, p => JsonSerializer.SerializeToElement(p.Value));
        var now = _timeProvider.GetUtcNow();
        await _pluginDataStore.ExecuteBatchAsync(
            pluginDataBatch =>
            {
                foreach (var userId in userIds)
                {
                    var id = $"{userId:N}:{notification.Key ?? Guid.NewGuid().ToString("N")}";
                    pluginDataBatch.Put(
                        NotificationData.Notifications,
                        new StoredNotification(id, userId, notification.Code, parameters, notification.Detail, notification.Link, now, IsRead: false),
                        null);
                }
            },
            CancellationToken.None);
        await _clientEvents.RaiseAsync(userIds, ChangedEvent);
    }

    /// <summary>Returns a page of a person's notifications, the newest first.</summary>
    /// <param name="userId">The person's account id.</param>
    /// <param name="cursor">The previous page's cursor; <see langword="null"/> for the first page.</param>
    /// <param name="limit">The most notifications to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The page.</returns>
    /// <exception cref="ArgumentException">The cursor is invalid.</exception>
    public Task<DataPage<StoredNotification>> GetPageAsync(Guid userId, string? cursor, int limit, CancellationToken cancellationToken)
    {
        return Notifications.Query().Where(NotificationData.UserId, userId).OrderByDescending(NotificationData.Created).Take(limit).After(cursor).ToPageAsync(cancellationToken);
    }

    /// <summary>Counts a person's unread notifications.</summary>
    /// <param name="userId">The person's account id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The number.</returns>
    public Task<long> CountUnreadAsync(Guid userId, CancellationToken cancellationToken)
    {
        return Unread(userId).CountAsync(cancellationToken);
    }

    /// <summary>Marks some of a person's notifications as read; ids that are not theirs or do not exist are ignored.</summary>
    /// <param name="userId">The person's account id.</param>
    /// <param name="ids">The notifications' ids.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when they are marked.</returns>
    public async Task MarkAsReadAsync(Guid userId, IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
    {
        foreach (var id in ids.Where(i => i is { Length: > 0 and <= DataCollection<StoredNotification>.MaxKeyLength }))
        {
            if (await Notifications.GetAsync(id, cancellationToken) is { Value.IsRead: false } storedItem && storedItem.Value.UserId == userId)
            {
                await MarkAsReadAsync(storedItem, cancellationToken);
            }
        }

        await _clientEvents.RaiseAsync([userId], ChangedEvent);
    }

    /// <summary>Marks all of a person's notifications as read.</summary>
    /// <param name="userId">The person's account id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when they are marked.</returns>
    public async Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        string? cursor = null;
        do
        {
            var page = await Unread(userId).Take(IPluginDataQuery<StoredNotification>.MaxTake).After(cursor).ToPageAsync(cancellationToken);
            foreach (var storedItem in page.Items)
            {
                await MarkAsReadAsync(storedItem, cancellationToken);
            }

            cursor = page.NextCursor;
        }
        while (cursor is not null);

        await _clientEvents.RaiseAsync([userId], ChangedEvent);
    }

    /// <summary>Deletes the notifications created before a time, read or not.</summary>
    /// <param name="createdBefore">The time.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when they are deleted.</returns>
    public async Task DeleteOldAsync(DateTimeOffset createdBefore, CancellationToken cancellationToken)
    {
        DataPage<StoredNotification> page;
        do
        {
            page = await Notifications.Query().WhereLessThan(NotificationData.Created, createdBefore).Take(DeleteBatchSize).ToPageAsync(cancellationToken);
            foreach (var storedItem in page.Items)
            {
                // A newer one may have taken its place since; the next round then no longer finds it.
                try
                {
                    await Notifications.DeleteAsync(storedItem.Key, storedItem.Version, cancellationToken);
                }
                catch (DataConflictException)
                {
                }
            }
        }
        while (page.NextCursor is not null);
    }

    private IPluginDataQuery<StoredNotification> Unread(Guid userId)
    {
        return Notifications.Query().Where(NotificationData.UserId, userId).Where(NotificationData.IsRead, false);
    }

    private async Task MarkAsReadAsync(StoredItem<StoredNotification> storedItem, CancellationToken cancellationToken)
    {
        try
        {
            await Notifications.PutAsync(storedItem.Value with { IsRead = true }, storedItem.Version, cancellationToken);
        }
        catch (DataConflictException)
        {
            // A newer notification took its place, which the person has not seen, or another tab was faster.
        }
    }
}
