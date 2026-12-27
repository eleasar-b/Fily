namespace EByte.Fily.Plugins.Notifications.Api;

/// <summary>How many notifications the signed-in person has not read.</summary>
/// <param name="Count">The number.</param>
public sealed record UnreadCountResponse(long Count);
