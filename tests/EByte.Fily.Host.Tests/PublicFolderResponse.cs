namespace EByte.Fily.Host.Tests;

/// <summary>A folder inside a share link.</summary>
/// <param name="Path">The shared folder first, this folder last.</param>
/// <param name="Children">The folder's contents.</param>
internal sealed record PublicFolderResponse(PublicNodeResponse[] Path, PublicNodeResponse[] Children);
