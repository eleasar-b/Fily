namespace EByte.Fily.Host.Tests;

/// <summary>A node as a share link shows it.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="Kind">Folder or File.</param>
/// <param name="Name">The node's name.</param>
/// <param name="Size">The file size.</param>
/// <param name="ItemCount">How many nodes a folder holds; only folder listings fill it in.</param>
/// <param name="HasThumbnail">Whether a thumbnail generator can make one of the file.</param>
internal sealed record PublicNodeResponse(Guid Id, string Kind, string Name, long Size, int? ItemCount = null, bool HasThumbnail = false);
