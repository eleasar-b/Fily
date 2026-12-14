namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>What a share link's visitors see before they open it.</summary>
/// <param name="Node">The shared folder or file.</param>
/// <param name="SharedBy">The name of the person who created the link.</param>
/// <param name="Expires">When the link stops working; <see langword="null"/> for never.</param>
/// <param name="Locked">Whether the visitor must enter the link's password before they can open it.</param>
public sealed record PublicShare(PublicNode Node, string SharedBy, DateTimeOffset? Expires, bool Locked);
