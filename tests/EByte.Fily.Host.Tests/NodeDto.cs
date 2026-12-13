namespace EByte.Fily.Host.Tests;

/// <summary>A node as the API returns it.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="ParentId">The parent folder's id.</param>
/// <param name="Kind">Folder or File.</param>
/// <param name="Name">The node's name.</param>
/// <param name="Size">The file size.</param>
internal sealed record NodeDto(Guid Id, Guid? ParentId, string Kind, string Name, long Size);
