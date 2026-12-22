namespace EByte.Fily.Host.Tests;

/// <summary>A recently changed file as the API returns it.</summary>
/// <param name="Id">The file's id.</param>
/// <param name="Name">The file's name.</param>
/// <param name="FolderId">The folder that holds it, if the caller may open it.</param>
/// <param name="Location">The readable folders above it.</param>
internal sealed record RecentFileResponse(Guid Id, string Name, Guid? FolderId, string Location);
