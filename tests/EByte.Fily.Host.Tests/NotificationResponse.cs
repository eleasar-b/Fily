using System.Text.Json;

namespace EByte.Fily.Host.Tests;

/// <summary>A notification as the API returns it.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Code">The stable code.</param>
/// <param name="Params">The values in the sentence.</param>
/// <param name="Detail">The English sentence.</param>
/// <param name="Link">The web UI path.</param>
/// <param name="Created">When it was created.</param>
/// <param name="IsRead">Whether the person has read it.</param>
internal sealed record NotificationResponse(string Id, string Code, Dictionary<string, JsonElement> Params, string Detail, string? Link, DateTimeOffset Created, bool IsRead);
