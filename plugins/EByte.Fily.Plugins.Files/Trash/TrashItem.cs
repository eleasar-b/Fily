using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Trash;

/// <summary>A folder or file in the trash, as the API shows it.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="Kind">Whether it is a folder or a file.</param>
/// <param name="Name">The name it had and gets back when restored, if still free.</param>
/// <param name="Size">The file's size in bytes; 0 for folders.</param>
/// <param name="Location">The folders it was deleted from, as in <c>Photos/2026</c>; empty for the top of a home folder.</param>
/// <param name="OwnerId">The account whose space it is in.</param>
/// <param name="Trashed">When it was deleted.</param>
/// <param name="ItemCount">How many folders and files a folder holds; <see langword="null"/> for files.</param>
public sealed record TrashItem(Guid Id, NodeKind Kind, string Name, long Size, string Location, Guid OwnerId, DateTimeOffset Trashed, int? ItemCount = null);
