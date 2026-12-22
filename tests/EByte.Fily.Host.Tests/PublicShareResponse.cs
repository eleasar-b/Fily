namespace EByte.Fily.Host.Tests;

/// <summary>What a share link's visitors see before they open it.</summary>
/// <param name="Node">The shared node.</param>
/// <param name="SharedBy">The link creator's name.</param>
/// <param name="Expires">When the link stops working.</param>
/// <param name="Locked">Whether the password is needed.</param>
internal sealed record PublicShareResponse(PublicNodeResponse Node, string SharedBy, DateTimeOffset? Expires, bool Locked);
