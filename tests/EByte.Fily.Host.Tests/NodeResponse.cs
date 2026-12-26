namespace EByte.Fily.Host.Tests;

/// <summary>A node as the API returns it.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="ParentId">The parent folder's id.</param>
/// <param name="OwnerId">The owner's account id.</param>
/// <param name="Kind">Folder or File.</param>
/// <param name="Name">The node's name.</param>
/// <param name="Size">The file size.</param>
/// <param name="Access">The caller's access: Read, Write, Share or Manage.</param>
/// <param name="HasLink">Whether the node has a share link; only folder listings fill it in.</param>
/// <param name="HasGrants">Whether the node is shared with people or groups by a grant on it; only folder listings fill it in.</param>
/// <param name="ItemCount">How many nodes a folder holds; only folder listings fill it in, and only for folders.</param>
/// <param name="HasThumbnail">Whether a thumbnail generator can make one of the file; listings fill it in.</param>
internal sealed record NodeResponse(Guid Id, Guid? ParentId, Guid OwnerId, string Kind, string Name, long Size, string Access, bool HasLink = false, bool HasGrants = false, int? ItemCount = null, bool HasThumbnail = false);
