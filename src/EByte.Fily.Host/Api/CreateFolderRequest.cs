namespace EByte.Fily.Host.Api;

/// <summary>The body of a request that creates a folder.</summary>
/// <param name="Name">The new folder's name.</param>
internal sealed record CreateFolderRequest(string Name);
