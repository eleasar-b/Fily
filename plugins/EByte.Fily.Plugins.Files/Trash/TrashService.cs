using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Plugins.Files.Access;
using Microsoft.Extensions.Configuration;

namespace EByte.Fily.Plugins.Files.Trash;

/// <summary>
/// Shows, restores and removes what is in the trash. A person sees what was deleted in their own space and
/// what they deleted elsewhere, as long as they may write to the folder it was deleted from. Nodes below a
/// deleted folder come back with it and are not listed on their own.
/// </summary>
public sealed class TrashService
{
    // The host's setting; its cleanup removes trash older than this and refuses invalid values at start.
    private const string RetentionDaysSetting = "Fily:Trash:RetentionDays";
    private const int DefaultRetentionDays = 30;

    private readonly IMetadataStore _metadataStore;
    private readonly IClientEvents _clientEvents;
    private readonly TimeProvider _timeProvider;
    private readonly IConfiguration _configuration;

    /// <summary>Creates the service.</summary>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="clientEvents">Tells the owners of removed files that their storage changed.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="configuration">The host's settings.</param>
    public TrashService(IMetadataStore metadataStore, IClientEvents clientEvents, TimeProvider timeProvider, IConfiguration configuration)
    {
        _metadataStore = metadataStore;
        _clientEvents = clientEvents;
        _timeProvider = timeProvider;
        _configuration = configuration;
    }

    /// <summary>Returns how many days a folder or file stays in the trash before it is removed for good.</summary>
    /// <returns>The days.</returns>
    public int GetRetentionDays()
    {
        return int.TryParse(_configuration[RetentionDaysSetting], out var days) && days > 0 ? days : DefaultRetentionDays;
    }

    /// <summary>Returns what is in the person's trash.</summary>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The items, most recently deleted first.</returns>
    public async Task<IReadOnlyList<TrashItem>> GetTrashAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        var metadata = _metadataStore;
        var trashedNodes = await metadata.GetTrashAsync(userAccount.Id, cancellationToken);
        var nodesById = (await metadata.GetNodesWithAncestorsAsync([.. trashedNodes.Select(n => n.Id)], cancellationToken)).ToDictionary(n => n.Id);
        var grants = await metadata.GetGrantsAsync(nodesById.Keys, cancellationToken);
        var childCounts = await metadata.GetChildCountsAsync([.. trashedNodes.Where(n => n.Kind == NodeKind.Folder).Select(n => n.Id)], cancellationToken);
        var trashItems = new List<TrashItem>();
        foreach (var trashedNode in trashedNodes)
        {
            var path = new List<Node>();
            for (var node = nodesById.GetValueOrDefault(trashedNode.Id); node is not null; node = node.ParentId is { } parentId ? nodesById.GetValueOrDefault(parentId) : null)
            {
                path.Insert(0, node);
            }

            if (IsRestorable(path, grants, userAccount))
            {
                var location = string.Join('/', path.Skip(1).SkipLast(1).Select(n => n.Name));
                trashItems.Add(new TrashItem(trashedNode.Id, trashedNode.Kind, trashedNode.Name, trashedNode.Size, location, trashedNode.OwnerId, trashedNode.Trashed!.Value,
                    trashedNode.Kind == NodeKind.Folder ? childCounts.GetValueOrDefault(trashedNode.Id) : null));
            }
        }

        return [.. trashItems.OrderByDescending(t => t.Trashed)];
    }

    /// <summary>Takes a node out of the trash, back into its folder. A taken name gets a number, as in <c>report (2).pdf</c>.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the node is back.</returns>
    /// <exception cref="NodeNotFoundException">The node is not in the person's trash.</exception>
    public async Task RestoreAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var node = await GetTrashedAsync(nodeId, userAccount, cancellationToken);
        for (var attempt = 1; attempt <= NodeName.MaxAttempts; attempt++)
        {
            if (await _metadataStore.TryRestoreNodeAsync(nodeId, attempt == 1 ? node.Name : NodeName.WithNumber(node.Name, attempt), cancellationToken))
            {
                return;
            }
        }

        throw new NameConflictException($"Found no free name for '{node.Name}'.");
    }

    /// <summary>Removes a node in the trash for good, with everything below it.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the node is removed.</returns>
    /// <exception cref="NodeNotFoundException">The node is not in the person's trash.</exception>
    public async Task RemoveAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var node = await GetTrashedAsync(nodeId, userAccount, cancellationToken);
        await _metadataStore.RemoveNodeAsync(nodeId, _timeProvider.GetUtcNow(), cancellationToken);
        await _clientEvents.RaiseAsync([node.OwnerId], IClientEvents.StorageChanged);
    }

    /// <summary>Removes everything in the person's trash for good.</summary>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the trash is empty.</returns>
    public async Task EmptyAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var trashItems = await GetTrashAsync(userAccount, cancellationToken);
        foreach (var trashItem in trashItems)
        {
            await _metadataStore.RemoveNodeAsync(trashItem.Id, now, cancellationToken);
        }

        await _clientEvents.RaiseAsync([.. trashItems.Select(t => t.OwnerId).Distinct()], IClientEvents.StorageChanged);
    }

    private async Task<Node> GetTrashedAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var metadata = _metadataStore;
        var path = await metadata.GetPathAsync(nodeId, cancellationToken);
        var grants = path.Count == 0 ? [] : await metadata.GetGrantsAsync([.. path.Select(n => n.Id)], cancellationToken);
        return IsRestorable(path, grants, userAccount) && (path[^1].OwnerId == userAccount.Id || path[^1].TrashedBy == userAccount.Id)
            ? path[^1]
            : throw new NodeNotFoundException($"There is no folder or file with id {nodeId} in your trash.");
    }

    /// <summary>Whether the last node of the path is at the top of the trash and the person may write to its folder.</summary>
    private static bool IsRestorable(IReadOnlyList<Node> path, IReadOnlyCollection<Grant> grants, UserAccount userAccount)
    {
        return path.Count >= 2
            && path[^1].Trashed is not null
            && AccessResolver.Resolve([.. path.SkipLast(1)], grants, userAccount) >= AccessLevel.Write;
    }
}
