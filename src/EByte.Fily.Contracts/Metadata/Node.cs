namespace EByte.Fily.Contracts.Metadata;

/// <summary>A folder or file in the file tree.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="ParentId">The id of the folder that holds the node; <see langword="null"/> for the root folder.</param>
/// <param name="OwnerId">The account whose space the node is in; its size counts against that account's quota.</param>
/// <param name="Kind">Whether the node is a folder or a file.</param>
/// <param name="Name">The node's name, unique within its parent folder.</param>
/// <param name="Size">The file's size in bytes; 0 for folders.</param>
/// <param name="BlobId">The id of the file's content in the blob store; <see langword="null"/> for folders.</param>
/// <param name="Created">When the node was created.</param>
/// <param name="Modified">When the node or its content last changed.</param>
public sealed record Node(
    Guid Id,
    Guid? ParentId,
    Guid OwnerId,
    NodeKind Kind,
    string Name,
    long Size,
    string? BlobId,
    DateTimeOffset Created,
    DateTimeOffset Modified)
{
    /// <summary>
    /// Gets when the node was moved to the trash; <see langword="null"/> if it is not in the trash. The nodes
    /// below a trashed folder keep <see langword="null"/>: they are in the trash with it.
    /// </summary>
    public DateTimeOffset? Trashed { get; init; }

    /// <summary>Gets the account that moved the node to the trash; <see langword="null"/> if it is not in the trash.</summary>
    public Guid? TrashedBy { get; init; }
}
