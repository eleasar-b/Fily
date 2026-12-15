using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files;

/// <summary>A folder or file as the API shows it to one person.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="ParentId">The id of the folder that holds it; <see langword="null"/> for a home folder.</param>
/// <param name="OwnerId">The account whose space it is in.</param>
/// <param name="Kind">Whether it is a folder or a file.</param>
/// <param name="Name">The name; empty for a home folder.</param>
/// <param name="Size">The file's size in bytes; 0 for folders.</param>
/// <param name="Created">When it was created.</param>
/// <param name="Modified">When it or its content last changed.</param>
/// <param name="Access">What the person may do with it.</param>
/// <param name="HasLink">Whether it has a share link; only folder listings fill it in.</param>
/// <param name="HasGrants">Whether it is shared with people or groups by a grant on it; only folder listings fill it in.</param>
/// <param name="ItemCount">How many folders and files a folder holds; only folder listings fill it in, and only for folders.</param>
/// <param name="HasThumbnail">Whether a thumbnail generator can make one of the file; listings fill it in.</param>
public sealed record NodeItem(
    Guid Id,
    Guid? ParentId,
    Guid OwnerId,
    NodeKind Kind,
    string Name,
    long Size,
    DateTimeOffset Created,
    DateTimeOffset Modified,
    AccessLevel Access,
    bool HasLink = false,
    bool HasGrants = false,
    int? ItemCount = null,
    bool HasThumbnail = false)
{
    /// <summary>Shows a node with the access a person has to it.</summary>
    /// <param name="node">The node.</param>
    /// <param name="accessLevel">The person's access.</param>
    /// <returns>The item.</returns>
    public static NodeItem From(Node node, AccessLevel accessLevel)
    {
        return new NodeItem(node.Id, node.ParentId, node.OwnerId, node.Kind, node.Name, node.Size, node.Created, node.Modified, accessLevel);
    }
}
