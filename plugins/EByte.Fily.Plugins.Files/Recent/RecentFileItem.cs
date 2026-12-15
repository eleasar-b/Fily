namespace EByte.Fily.Plugins.Files.Recent;

/// <summary>A recently changed file, as the API shows it.</summary>
/// <param name="Id">The file's id.</param>
/// <param name="Name">The file's name.</param>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Modified">When the file or its content last changed.</param>
/// <param name="OwnerId">The account whose space the file is in.</param>
/// <param name="FolderId">The folder that holds the file, if the person may open it; else <see langword="null"/>.</param>
/// <param name="Location">The folders above the file that the person may read, as in <c>Photos/2026</c>.</param>
/// <param name="HasThumbnail">Whether a thumbnail generator can make one of the file.</param>
public sealed record RecentFileItem(Guid Id, string Name, long Size, DateTimeOffset Modified, Guid OwnerId, Guid? FolderId, string Location, bool HasThumbnail);
