using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Search;

/// <summary>A folder or file that a search found.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="ParentId">The id of the folder that holds it.</param>
/// <param name="Kind">Whether it is a folder or a file.</param>
/// <param name="Name">The name.</param>
/// <param name="Size">The file's size in bytes; 0 for folders.</param>
/// <param name="Modified">When it or its content last changed.</param>
/// <param name="Location">
/// The folders above it that the person may read, as in <c>Projects/2026</c>; empty for the top of their own
/// space or for a node shared on its own.
/// </param>
/// <param name="Shared">Whether it is in someone else's space.</param>
/// <param name="Access">What the person may do with it.</param>
internal sealed record SearchItem(Guid Id, Guid ParentId, NodeKind Kind, string Name, long Size, DateTimeOffset Modified, string Location, bool Shared, AccessLevel Access);
