namespace EByte.Fily.Plugins.Files.Downloads;

/// <summary>One entry of a ZIP download.</summary>
/// <param name="Path">The entry's path in the archive; a folder's ends with <c>/</c>.</param>
/// <param name="BlobId">The id of a file's content; <see langword="null"/> for a folder.</param>
/// <param name="Modified">When the folder or file was last changed.</param>
public sealed record ZipItem(string Path, string? BlobId, DateTimeOffset Modified);
