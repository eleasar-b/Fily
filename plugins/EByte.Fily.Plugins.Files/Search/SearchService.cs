using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Plugins.Files.Access;

namespace EByte.Fily.Plugins.Files.Search;

/// <summary>Finds folders and files by name among those a person may read: their own and those shared with them.</summary>
public sealed class SearchService
{
    /// <summary>The most results a search returns.</summary>
    public const int MaxResults = 50;

    private const int MaxTextLength = 255;

    private readonly IFilyStores _filyStores;

    /// <summary>Creates the service.</summary>
    /// <param name="filyStores">The stores.</param>
    public SearchService(IFilyStores filyStores)
    {
        _filyStores = filyStores;
    }

    /// <summary>Finds folders and files whose name contains a text.</summary>
    /// <param name="text">The text, compared case-insensitively.</param>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>At most <see cref="MaxResults"/> items, folders first, then by name.</returns>
    /// <exception cref="ArgumentException">The text is empty or too long.</exception>
    public async Task<IReadOnlyList<SearchItem>> SearchAsync(string? text, UserAccount userAccount, CancellationToken cancellationToken)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
        {
            throw new ArgumentException($"Search for 1 to {MaxTextLength} characters.", nameof(text));
        }

        // Three queries however many results: the matches, all folders above them, their grants.
        var metadata = _filyStores.Metadata;
        var foundNodes = await metadata.SearchNodesAsync(userAccount.Id, userAccount.Groups, text, MaxResults, cancellationToken);
        var nodesById = (await metadata.GetNodesWithAncestorsAsync([.. foundNodes.Select(n => n.Id)], cancellationToken)).ToDictionary(n => n.Id);
        var grants = await metadata.GetGrantsAsync(nodesById.Keys, cancellationToken);
        var searchItems = new List<SearchItem>();
        foreach (var foundNode in foundNodes)
        {
            var path = new List<Node>();
            for (var node = nodesById.GetValueOrDefault(foundNode.Id); node is not null; node = node.ParentId is { } parentId ? nodesById.GetValueOrDefault(parentId) : null)
            {
                path.Insert(0, node);
            }

            // The store finds candidates; the same rules as everywhere else decide (trash above, closest grant).
            var accessLevel = AccessResolver.Resolve(path, grants, userAccount);
            if (accessLevel < AccessLevel.Read)
            {
                continue;
            }

            // Only folders the person may read show up in the location; the home folder (index 0) never does.
            var location = new List<string>();
            for (var i = path.Count - 2; i > 0 && AccessResolver.Resolve(path.Take(i + 1).ToList(), grants, userAccount) >= AccessLevel.Read; i--)
            {
                location.Insert(0, path[i].Name);
            }

            searchItems.Add(new SearchItem(
                foundNode.Id, foundNode.ParentId!.Value, foundNode.Kind, foundNode.Name, foundNode.Size, foundNode.Modified,
                string.Join('/', location), foundNode.OwnerId != userAccount.Id, accessLevel));
        }

        return searchItems;
    }
}
