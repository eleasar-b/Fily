namespace EByte.Fily.Plugins.Notifications.Api;

/// <summary>One page of the signed-in person's notifications.</summary>
/// <param name="Items">The notifications, the newest first.</param>
/// <param name="NextCursor">Gives the next page; <see langword="null"/> on the last one.</param>
public sealed record NotificationPageResponse(IReadOnlyList<NotificationResponse> Items, string? NextCursor);
