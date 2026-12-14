namespace EByte.Fily.Host.Tests;

/// <summary>A node as a share link shows it.</summary>
/// <param name="Id">The node's id.</param>
/// <param name="Kind">Folder or File.</param>
/// <param name="Name">The node's name.</param>
/// <param name="Size">The file size.</param>
internal sealed record PublicNodeDto(Guid Id, string Kind, string Name, long Size);
