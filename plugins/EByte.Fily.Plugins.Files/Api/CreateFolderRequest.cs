namespace EByte.Fily.Plugins.Files.Api;

/// <summary>The body of a request that creates a folder.</summary>
/// <param name="Name">The new folder's name.</param>
public sealed record CreateFolderRequest(string Name);
