using System.Text.Json;

namespace EByte.Fily.Plugins.Notifications.Storage;

/// <summary>A notification of one person as stored.</summary>
/// <param name="Id">Its id; the same for notifications of the person about the same thing, so a newer one replaces the older.</param>
/// <param name="UserId">The person's account id.</param>
/// <param name="Code">The stable code.</param>
/// <param name="Params">The values in the sentence, by name.</param>
/// <param name="Detail">The English sentence.</param>
/// <param name="Link">The web UI path that shows what it is about, if any.</param>
/// <param name="Created">When it was created.</param>
/// <param name="IsRead">Whether the person has read it.</param>
public sealed record StoredNotification(
    string Id,
    Guid UserId,
    string Code,
    IReadOnlyDictionary<string, JsonElement> Params,
    string Detail,
    string? Link,
    DateTimeOffset Created,
    bool IsRead);
