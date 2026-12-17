using EByte.Fily.Contracts.Data;

namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>Reads and writes share links in the plug-in's data store.</summary>
public sealed class ShareLinkStore
{
    private const int MaxAttempts = 5;

    private readonly IPluginDataStore _pluginDataStore;

    /// <summary>Creates the store.</summary>
    /// <param name="pluginDataStore">The plug-in's data store.</param>
    public ShareLinkStore(IPluginDataStore pluginDataStore)
    {
        _pluginDataStore = pluginDataStore;
    }

    private IPluginDataCollection<ShareLink> Links => _pluginDataStore.Collection(ShareLinkData.Links);

    /// <summary>Returns a share link by its token.</summary>
    /// <param name="token">The link's token, compared exactly.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The link, or <see langword="null"/> if there is none with that token.</returns>
    public async Task<ShareLink?> GetAsync(string token, CancellationToken cancellationToken)
    {
        if (token.Length is 0 or > DataCollection<ShareLink>.MaxKeyLength)
        {
            return null;
        }

        return (await Links.GetAsync(token, cancellationToken))?.Value;
    }

    /// <summary>Returns the share links of nodes.</summary>
    /// <param name="nodeIds">The nodes' ids.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The links, in no particular order; nodes without one are left out.</returns>
    public async Task<IReadOnlyList<ShareLink>> GetByNodesAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken)
    {
        var shareLinks = new List<ShareLink>();
        // Each node has at most one link, so a chunk of ids fits on one page.
        foreach (var chunk in nodeIds.Distinct().Chunk(IPluginDataQuery<ShareLink>.MaxTake))
        {
            var page = await Links.Query().WhereIn(ShareLinkData.NodeId, chunk).Take(IPluginDataQuery<ShareLink>.MaxTake).ToPageAsync(cancellationToken);
            shareLinks.AddRange(page.Items.Select(i => i.Value));
        }

        return shareLinks;
    }

    /// <summary>Returns the share links a person created.</summary>
    /// <param name="createdBy">The person's account id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The links, in no particular order.</returns>
    public async Task<IReadOnlyList<ShareLink>> GetCreatedByAsync(Guid createdBy, CancellationToken cancellationToken)
    {
        var shareLinks = new List<ShareLink>();
        string? cursor = null;
        do
        {
            var page = await Links.Query().Where(ShareLinkData.CreatedBy, createdBy).Take(IPluginDataQuery<ShareLink>.MaxTake).After(cursor).ToPageAsync(cancellationToken);
            shareLinks.AddRange(page.Items.Select(i => i.Value));
            cursor = page.NextCursor;
        }
        while (cursor is not null);
        return shareLinks;
    }

    /// <summary>
    /// Adds a node's share link or, if the node has one, changes its expiry and password hash; the
    /// stored token, creator and creation time then stay.
    /// </summary>
    /// <param name="shareLink">The link.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The link as stored.</returns>
    /// <exception cref="DataConflictException">Other requests kept changing the node's link.</exception>
    public async Task<ShareLink> SetAsync(ShareLink shareLink, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var page = await Links.Query().Where(ShareLinkData.NodeId, shareLink.NodeId).Take(1).ToPageAsync(cancellationToken);
                if (page.Items.Count == 0)
                {
                    // A new key, and the unique node index refuses a second link of the same node.
                    return (await Links.PutAsync(shareLink, 0, cancellationToken)).Value;
                }

                var existing = page.Items[0];
                var changed = existing.Value with { Expires = shareLink.Expires, PasswordHash = shareLink.PasswordHash };
                return (await Links.PutAsync(changed, existing.Version, cancellationToken)).Value;
            }
            catch (DataConflictException) when (attempt < MaxAttempts)
            {
                // Another request changed or created the node's link in between: the last one wins.
            }
        }
    }

    /// <summary>Removes a node's share link. Removing one that does not exist does nothing.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the link is removed.</returns>
    public async Task RemoveAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        var page = await Links.Query().Where(ShareLinkData.NodeId, nodeId).Take(1).ToPageAsync(cancellationToken);
        foreach (var storedItem in page.Items)
        {
            await Links.DeleteAsync(storedItem.Key, null, cancellationToken);
        }
    }

    /// <summary>Removes a link by its token, such as one whose node is gone for good.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the link is removed.</returns>
    public async Task RemoveByTokenAsync(string token, CancellationToken cancellationToken)
    {
        await Links.DeleteAsync(token, null, cancellationToken);
    }
}
