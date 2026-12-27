namespace EByte.Fily.Host.Tests;

/// <summary>A page of notifications as the API returns it.</summary>
/// <param name="Items">The notifications.</param>
/// <param name="NextCursor">Gives the next page.</param>
internal sealed record NotificationPageResponse(NotificationResponse[] Items, string? NextCursor);
