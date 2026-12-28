namespace EByte.Fily.Plugins.Notifications.Api;

/// <summary>Which notifications to mark as read.</summary>
/// <param name="Ids">Their ids, at most 100; <see langword="null"/> for all of the person's.</param>
public sealed record MarkAsReadRequest(IReadOnlyList<string>? Ids);
