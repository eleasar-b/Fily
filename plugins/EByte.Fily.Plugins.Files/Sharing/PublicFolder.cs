namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>A folder inside a share link.</summary>
/// <param name="Path">The shared folder first, this folder last.</param>
/// <param name="Children">The folders and files in it: folders first, then files, each by name.</param>
public sealed record PublicFolder(IReadOnlyList<PublicNode> Path, IReadOnlyList<PublicNode> Children);
