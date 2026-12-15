using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Plugins.Files.Access;
using EByte.Fily.Plugins.Files.Previews;

namespace EByte.Fily.Plugins.Files.Recent;

/// <summary>Finds the files a person may read that changed most recently, in their own space and in what others shared with them.</summary>
public sealed class RecentFileService
{
    /// <summary>The most files the Recent page shows.</summary>
    public const int Limit = 50;

    private readonly IMetadataStore _metadataStore;
    private readonly ThumbnailService _thumbnailService;

    /// <summary>Creates the service.</summary>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="thumbnailService">Tells which files have thumbnails.</param>
    public RecentFileService(IMetadataStore metadataStore, ThumbnailService thumbnailService)
    {
        _metadataStore = metadataStore;
        _thumbnailService = thumbnailService;
    }

    /// <summary>Returns the files the person may read, most recently changed first.</summary>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>At most <see cref="Limit"/> files.</returns>
    public async Task<IReadOnlyList<RecentFileItem>> GetRecentAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        var metadata = _metadataStore;
        var home = await metadata.GetOrCreateHomeAsync(userAccount.Id, cancellationToken);
        var grantedNodes = await metadata.GetGrantedNodesAsync(userAccount.Id, userAccount.Groups, cancellationToken);
        Guid[] rootIds = [home.Id, .. grantedNodes.Where(n => n.OwnerId != userAccount.Id).Select(n => n.Id).Distinct()];

        // shortcut: asks for twice the limit so files hidden by a trashed folder above a shared node or by a closer grant rarely leave the page short.
        var files = await metadata.GetRecentFilesAsync(rootIds, Limit * 2, cancellationToken);
        var nodesById = (await metadata.GetNodesWithAncestorsAsync([.. files.Select(f => f.Id)], cancellationToken)).ToDictionary(n => n.Id);
        var grants = await metadata.GetGrantsAsync(nodesById.Keys, cancellationToken);
        var recentFileItems = new List<RecentFileItem>();
        var thumbnailCheck = _thumbnailService.CreateCheck();
        foreach (var file in files)
        {
            var path = NodeLocation.GetPath(nodesById, file.Id);
            if (AccessResolver.Resolve(path, grants, userAccount) >= AccessLevel.Read)
            {
                var nodeLocation = NodeLocation.Of(path, grants, userAccount);
                recentFileItems.Add(new RecentFileItem(file.Id, file.Name, file.Size, file.Modified, file.OwnerId, nodeLocation.FolderId, nodeLocation.Location, thumbnailCheck.HasThumbnail(file)));
            }
        }

        return [.. recentFileItems.Take(Limit)];
    }
}
