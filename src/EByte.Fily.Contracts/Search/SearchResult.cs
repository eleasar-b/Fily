namespace EByte.Fily.Contracts.Search;

/// <summary>One thing a search found.</summary>
/// <param name="Type">What it is, such as <c>folder</c> or <c>file</c>; with <paramref name="Id"/> it lets a client use the provider's own API.</param>
/// <param name="Id">Its id at the provider.</param>
/// <param name="Title">The main line, usually its name.</param>
/// <param name="Detail">A second line, such as where it is; <see langword="null"/> for none.</param>
/// <param name="Icon">SVG path data (24x24, stroked) for the web UI; <see langword="null"/> for none.</param>
/// <param name="Url">The web UI path that opens it, or the URL that downloads it when <paramref name="DownloadName"/> is set.</param>
/// <param name="DownloadName">The file name to save it under, if opening it means downloading it; otherwise <see langword="null"/>.</param>
public sealed record SearchResult(string Type, string Id, string Title, string? Detail, string? Icon, string Url, string? DownloadName = null);
