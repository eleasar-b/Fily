using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Plugins.Notifications.Storage;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Notifications.Api;

/// <summary>The signed-in person's notifications, below <c>/api/ebyte.fily.notifications</c>.</summary>
[ApiController]
[Route("")]
public sealed class NotificationsController : ControllerBase
{
    private const int MaxLimit = 100;

    private readonly NotificationStore _notificationStore;

    /// <summary>Creates the controller.</summary>
    /// <param name="notificationStore">The stored notifications.</param>
    public NotificationsController(NotificationStore notificationStore)
    {
        _notificationStore = notificationStore;
    }

    /// <summary>Returns the person's notifications, the newest first.</summary>
    /// <param name="cursor">The <c>nextCursor</c> of the previous page; leave it out for the first page.</param>
    /// <param name="limit">The most notifications to return, 1 to 100.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A page; 400 for an invalid cursor or limit.</returns>
    [HttpGet("")]
    public async Task<NotificationPageResponse> GetNotifications(string? cursor, int limit = 20, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > MaxLimit)
        {
            throw new ProblemException(new FieldProblem("limit", FilyProblems.InvalidValue));
        }

        DataPage<StoredNotification> page;
        try
        {
            page = await _notificationStore.GetPageAsync(HttpContext.GetUserAccount().Id, cursor, limit, cancellationToken);
        }
        catch (ArgumentException) when (cursor is not null)
        {
            throw new ProblemException(new FieldProblem("cursor", FilyProblems.InvalidValue));
        }

        return new NotificationPageResponse([.. page.Items.Select(i => ToResponse(i.Value))], page.NextCursor);
    }

    /// <summary>Returns how many notifications the person has not read.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number.</returns>
    [HttpGet("unread-count")]
    public async Task<UnreadCountResponse> GetUnreadCount(CancellationToken cancellationToken)
    {
        return new UnreadCountResponse(await _notificationStore.CountUnreadAsync(HttpContext.GetUserAccount().Id, cancellationToken));
    }

    /// <summary>Marks some or all of the person's notifications as read; unknown ids are ignored.</summary>
    /// <param name="markAsReadRequest">Which ones.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204; 400 for too many ids.</returns>
    [HttpPost("read")]
    public async Task<NoContentResult> MarkAsRead(MarkAsReadRequest markAsReadRequest, CancellationToken cancellationToken)
    {
        var userId = HttpContext.GetUserAccount().Id;
        if (markAsReadRequest.Ids is null)
        {
            await _notificationStore.MarkAllAsReadAsync(userId, cancellationToken);
        }
        else if (markAsReadRequest.Ids.Count > MaxLimit)
        {
            throw new ProblemException(new FieldProblem("ids", FilyProblems.InvalidValue));
        }
        else
        {
            await _notificationStore.MarkAsReadAsync(userId, markAsReadRequest.Ids, cancellationToken);
        }

        return NoContent();
    }

    /// <summary>Deletes one of the person's notifications; an unknown id is ignored.</summary>
    /// <param name="id">The notification's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpDelete("{id}")]
    public async Task<NoContentResult> DeleteNotification(string id, CancellationToken cancellationToken)
    {
        await _notificationStore.DeleteAsync(HttpContext.GetUserAccount().Id, id, cancellationToken);
        return NoContent();
    }

    /// <summary>Deletes all of the person's notifications, read or not.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpDelete("")]
    public async Task<NoContentResult> DeleteNotifications(CancellationToken cancellationToken)
    {
        await _notificationStore.DeleteAllAsync(HttpContext.GetUserAccount().Id, cancellationToken);
        return NoContent();
    }

    private static NotificationResponse ToResponse(StoredNotification storedNotification)
    {
        return new NotificationResponse(
            storedNotification.Id,
            storedNotification.Code,
            storedNotification.Params,
            storedNotification.Detail,
            storedNotification.Link,
            storedNotification.Created,
            storedNotification.IsRead);
    }
}
