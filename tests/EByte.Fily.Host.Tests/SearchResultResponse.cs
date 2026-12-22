namespace EByte.Fily.Host.Tests;

/// <summary>A search result as the API returns it.</summary>
/// <param name="Type">folder or file for the Files plug-in.</param>
/// <param name="Id">The id at the provider.</param>
/// <param name="Title">The main line.</param>
/// <param name="Detail">The second line.</param>
/// <param name="Url">The path that opens it, or the download URL.</param>
/// <param name="DownloadName">The file name when opening it downloads it.</param>
internal sealed record SearchResultResponse(string Type, string Id, string Title, string? Detail, string Url, string? DownloadName);
