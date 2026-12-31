using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Search;
using EByte.Fily.Plugins.Files.Access;

namespace EByte.Fily.Plugins.Files.Search;

/// <summary>
/// Puts folders and files into Fily's search: those whose name contains the text, among the person's own and
/// those shared with them. A folder opens itself, a file opens the folder that holds it, and a file shared on
/// its own, whose folder the person may not read, downloads.
/// </summary>
internal sealed class FileSearchProvider : ISearchProvider
{
    // The web UI's icons (ui/icons.js).
    private const string FolderIcon = "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z";
    private const string FileIcon = "M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8zM14 3v5h5";

    private readonly IMetadataStore _metadataStore;

    /// <summary>Creates the provider.</summary>
    /// <param name="metadataStore">The metadata store.</param>
    public FileSearchProvider(IMetadataStore metadataStore)
    {
        _metadataStore = metadataStore;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SearchResult>> SearchAsync(string text, UserAccount userAccount, int limit, CancellationToken cancellationToken)
    {
        // Three queries however many results: the matches, all folders above them, their grants.
        var metadata = _metadataStore;
        var foundNodes = await metadata.SearchNodesAsync(userAccount.Id, userAccount.Groups, text, limit, cancellationToken);
        var nodesById = (await metadata.GetNodesWithAncestorsAsync([.. foundNodes.Select(n => n.Id)], cancellationToken)).ToDictionary(n => n.Id);
        var grants = await metadata.GetGrantsAsync(nodesById.Keys, cancellationToken);
        var searchResults = new List<SearchResult>();
        foreach (var foundNode in foundNodes)
        {
            var path = new List<Node>();
            for (var node = nodesById.GetValueOrDefault(foundNode.Id); node is not null; node = node.ParentId is { } parentId ? nodesById.GetValueOrDefault(parentId) : null)
            {
                path.Insert(0, node);
            }

            // The store finds candidates; the same rules as everywhere else decide (trash above, closest grant).
            if (AccessResolver.Resolve(path, grants, userAccount) < AccessLevel.Read)
            {
                continue;
            }

            // Only folders the person may read show up in the detail; the home folder (index 0) never does.
            var shared = foundNode.OwnerId != userAccount.Id;
            var detail = new List<string>();
            for (var i = path.Count - 2; i > 0 && AccessResolver.Resolve(path.Take(i + 1).ToList(), grants, userAccount) >= AccessLevel.Read; i--)
            {
                detail.Insert(0, path[i].Name);
            }

            detail.Insert(0, shared ? "Shared with me" : "My files");
            searchResults.Add(ToSearchResult(foundNode, string.Join('/', detail), parentReadable: !shared || detail.Count > 1));
        }

        return searchResults;
    }

    private static SearchResult ToSearchResult(Node node, string detail, bool parentReadable)
    {
        var id = node.Id.ToString();
        if (node.Kind == NodeKind.Folder)
        {
            return new SearchResult("folder", id, node.Name, detail, FolderIcon, $"/files/{id}");
        }

        return parentReadable
            ? new SearchResult("file", id, node.Name, detail, FileIcon, $"/files/{node.ParentId}")
            : new SearchResult("file", id, node.Name, detail, FileIcon, $"/api/ebyte.fily.files/{id}/content", node.Name);
    }
}
