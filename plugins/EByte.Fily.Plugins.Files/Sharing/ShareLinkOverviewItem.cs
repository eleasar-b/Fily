using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>One of the person's own share links, with the folder or file it shares, for the Share links page.</summary>
/// <param name="NodeId">The shared folder or file.</param>
/// <param name="Kind">Whether a folder or a file is shared.</param>
/// <param name="Name">The shared node's name.</param>
/// <param name="OwnerId">The account whose space the node is in.</param>
/// <param name="FolderId">The folder that holds the node, if the person may open it; else <see langword="null"/>.</param>
/// <param name="Location">The folders above the node that the person may read, as in <c>Photos/2026</c>.</param>
/// <param name="Path">The link's path, such as <c>/s/abc</c>; the web UI puts its own origin in front.</param>
/// <param name="Created">When the link was created.</param>
/// <param name="Expires">When the link stops working; <see langword="null"/> for never.</param>
/// <param name="HasPassword">Whether visitors must enter a password.</param>
public sealed record ShareLinkOverviewItem(
    Guid NodeId,
    NodeKind Kind,
    string Name,
    Guid OwnerId,
    Guid? FolderId,
    string Location,
    string Path,
    DateTimeOffset Created,
    DateTimeOffset? Expires,
    bool HasPassword);
