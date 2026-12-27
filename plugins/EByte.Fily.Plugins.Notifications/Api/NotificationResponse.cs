using System.Text.Json;

namespace EByte.Fily.Plugins.Notifications.Api;

/// <summary>A notification of the signed-in person.</summary>
/// <param name="Id">Its id, to mark it as read.</param>
/// <param name="Code">The stable code, such as <c>files.shared-with-you</c>, which clients translate.</param>
/// <param name="Params">The values in the sentence, by name.</param>
/// <param name="Detail">The English sentence to show without a translation.</param>
/// <param name="Link">The web UI path that shows what it is about; <see langword="null"/> for none.</param>
/// <param name="Created">When it was created.</param>
/// <param name="IsRead">Whether the person has read it.</param>
public sealed record NotificationResponse(
    string Id,
    string Code,
    IReadOnlyDictionary<string, JsonElement> Params,
    string Detail,
    string? Link,
    DateTimeOffset Created,
    bool IsRead);
