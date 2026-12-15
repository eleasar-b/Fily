using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Search;

namespace EByte.Fily.Plugins.Files.Search;

/// <summary>
/// Puts folders and files into Fily's search. A folder opens itself, a file opens the folder that holds it,
/// and a file shared on its own, whose folder the person may not read, downloads.
/// </summary>
internal sealed class FileSearchProvider : ISearchProvider
{
    // The web UI's icons (ui/icons.js).
    private const string FolderIcon = "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z";
    private const string FileIcon = "M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8zM14 3v5h5";

    private readonly SearchService _searchService;

    /// <summary>Creates the provider.</summary>
    /// <param name="searchService">Finds folders and files.</param>
    public FileSearchProvider(SearchService searchService)
    {
        _searchService = searchService;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SearchResult>> SearchAsync(string text, UserAccount userAccount, int limit, CancellationToken cancellationToken)
    {
        var searchItems = await _searchService.SearchAsync(text, userAccount, limit, cancellationToken);
        return [.. searchItems.Select(ToSearchResult)];
    }

    private static SearchResult ToSearchResult(SearchItem searchItem)
    {
        var place = searchItem.Shared ? "Shared with me" : "My files";
        var detail = searchItem.Location.Length == 0 ? place : $"{place}/{searchItem.Location}";
        var id = searchItem.Id.ToString();
        if (searchItem.Kind == NodeKind.Folder)
        {
            return new SearchResult("folder", id, searchItem.Name, detail, FolderIcon, $"/files/{id}");
        }

        var parentReadable = !searchItem.Shared || searchItem.Location.Length > 0;
        return parentReadable
            ? new SearchResult("file", id, searchItem.Name, detail, FileIcon, $"/files/{searchItem.ParentId}")
            : new SearchResult("file", id, searchItem.Name, detail, FileIcon, $"/api/files/{id}/content", searchItem.Name);
    }
}
