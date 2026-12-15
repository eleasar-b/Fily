using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>A folder or file as a share link shows it to anyone: no owner, no access, no ids of folders above the link.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="Kind">Whether it is a folder or a file.</param>
/// <param name="Name">The name.</param>
/// <param name="Size">The file's size in bytes; 0 for folders.</param>
/// <param name="Modified">When it or its content last changed.</param>
/// <param name="ItemCount">How many folders and files a folder holds; only folder listings fill it in, and only for folders.</param>
/// <param name="HasThumbnail">Whether a thumbnail generator can make one of the file.</param>
public sealed record PublicNode(Guid Id, NodeKind Kind, string Name, long Size, DateTimeOffset Modified, int? ItemCount = null, bool HasThumbnail = false)
{
    /// <summary>Shows a node to visitors of a share link.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The item.</returns>
    public static PublicNode From(Node node)
    {
        return new PublicNode(node.Id, node.Kind, node.Name, node.Size, node.Modified);
    }
}
