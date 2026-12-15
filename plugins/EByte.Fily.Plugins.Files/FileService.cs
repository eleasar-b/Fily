using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Plugins.Files.Access;
using EByte.Fily.Plugins.Files.Previews;
using EByte.Fily.Plugins.Files.Sharing;

namespace EByte.Fily.Plugins.Files;

/// <summary>
/// Reads and changes the file tree through the stores that plug-ins provide, for one person at a
/// time. A node the person may not read, and a node in the trash, does not exist for them (<see cref="NodeNotFoundException"/>).
/// </summary>
public sealed class FileService
{
    private readonly IMetadataStore _metadataStore;
    private readonly IBlobStore _blobStore;
    private readonly ShareLinkStore _shareLinkStore;
    private readonly TimeProvider _timeProvider;
    private readonly ThumbnailService _thumbnailService;

    /// <summary>Creates the service.</summary>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="blobStore">The blob store.</param>
    /// <param name="shareLinkStore">The share links, to mark linked nodes.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    /// <param name="thumbnailService">Tells which files have thumbnails.</param>
    public FileService(IMetadataStore metadataStore, IBlobStore blobStore, ShareLinkStore shareLinkStore, TimeProvider timeProvider, ThumbnailService thumbnailService)
    {
        _metadataStore = metadataStore;
        _blobStore = blobStore;
        _shareLinkStore = shareLinkStore;
        _timeProvider = timeProvider;
        _thumbnailService = thumbnailService;
    }

    /// <summary>Returns a person's home folder, the root of their space.</summary>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The home folder.</returns>
    public async Task<NodeItem> GetHomeAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        return NodeItem.From(await _metadataStore.GetOrCreateHomeAsync(userAccount.Id, cancellationToken), AccessLevel.Manage);
    }

    /// <summary>Returns a folder.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="userAccount">The person; they need read access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The folder.</returns>
    /// <exception cref="NodeNotFoundException">There is no folder with that id that the person may read.</exception>
    public async Task<NodeItem> GetFolderAsync(Guid folderId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var nodeAccess = await GetAccessAsync(folderId, NodeKind.Folder, userAccount, AccessLevel.Read, cancellationToken);
        return NodeItem.From(nodeAccess.Node, nodeAccess.AccessLevel);
    }

    /// <summary>Returns a folder and the folders above it that the person may read, for breadcrumbs.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="userAccount">The person; they need read access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The folders, the highest the person may read first and the folder last.</returns>
    /// <exception cref="NodeNotFoundException">There is no folder with that id that the person may read.</exception>
    public async Task<IReadOnlyList<NodeItem>> GetPathAsync(Guid folderId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var nodeAccess = await GetAccessAsync(folderId, NodeKind.Folder, userAccount, AccessLevel.Read, cancellationToken);
        var nodeItems = new List<NodeItem>();
        for (var i = nodeAccess.Path.Count - 1; i >= 0; i--)
        {
            var accessLevel = AccessResolver.Resolve(nodeAccess.Path.Take(i + 1).ToList(), nodeAccess.Grants, userAccount);
            if (accessLevel < AccessLevel.Read)
            {
                break;
            }

            nodeItems.Insert(0, NodeItem.From(nodeAccess.Path[i], accessLevel));
        }

        return nodeItems;
    }

    /// <summary>Returns the nodes in a folder, folders first, then by name.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="userAccount">The person; they need read access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The folder's children.</returns>
    /// <exception cref="NodeNotFoundException">There is no folder with that id that the person may read.</exception>
    public async Task<IReadOnlyList<NodeItem>> GetChildrenAsync(Guid folderId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var nodeAccess = await GetAccessAsync(folderId, NodeKind.Folder, userAccount, AccessLevel.Read, cancellationToken);
        var metadata = _metadataStore;
        var nodes = await metadata.GetChildrenAsync(folderId, cancellationToken);
        Guid[] nodeIds = [.. nodes.Select(n => n.Id)];
        var grants = nodeAccess.Grants.Concat(await metadata.GetGrantsAsync(nodeIds, cancellationToken)).ToList();
        var linkedNodeIds = (await _shareLinkStore.GetByNodesAsync(nodeIds, cancellationToken)).Select(s => s.NodeId).ToHashSet();
        var grantedNodeIds = grants.Select(g => g.NodeId).ToHashSet();
        // shortcut: counts children the person may not see (a closer grant below a share), only the number leaks; filter per child if that matters.
        var childCounts = await metadata.GetChildCountsAsync([.. nodes.Where(n => n.Kind == NodeKind.Folder).Select(n => n.Id)], cancellationToken);
        var thumbnailCheck = _thumbnailService.CreateCheck();
        return [.. nodes
            .Select(n => NodeItem.From(n, AccessResolver.Resolve([.. nodeAccess.Path, n], grants, userAccount)) with
            {
                HasLink = linkedNodeIds.Contains(n.Id),
                HasGrants = grantedNodeIds.Contains(n.Id),
                ItemCount = n.Kind == NodeKind.Folder ? childCounts.GetValueOrDefault(n.Id) : null,
                HasThumbnail = thumbnailCheck.HasThumbnail(n),
            })
            .Where(n => n.Access >= AccessLevel.Read)
            .OrderBy(n => n.Kind)
            .ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Returns the folders and files that others have given the person access to.</summary>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The nodes, folders first, then by name.</returns>
    public async Task<IReadOnlyList<NodeItem>> GetSharedWithMeAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        // Three queries however many nodes are shared: the nodes, all folders above them, their grants.
        var metadata = _metadataStore;
        var grantedNodes = await metadata.GetGrantedNodesAsync(userAccount.Id, userAccount.Groups, cancellationToken);
        Guid[] nodeIds = [.. grantedNodes.Where(n => n.OwnerId != userAccount.Id).Select(n => n.Id).Distinct()];
        var nodesById = (await metadata.GetNodesWithAncestorsAsync(nodeIds, cancellationToken)).ToDictionary(n => n.Id);
        var grants = await metadata.GetGrantsAsync(nodesById.Keys, cancellationToken);
        var nodeItems = new List<NodeItem>();
        var thumbnailCheck = _thumbnailService.CreateCheck();
        foreach (var nodeId in nodeIds)
        {
            var path = new List<Node>();
            for (var node = nodesById.GetValueOrDefault(nodeId); node is not null; node = node.ParentId is { } parentId ? nodesById.GetValueOrDefault(parentId) : null)
            {
                path.Insert(0, node);
            }

            var accessLevel = AccessResolver.Resolve(path, grants, userAccount);
            if (accessLevel >= AccessLevel.Read)
            {
                nodeItems.Add(NodeItem.From(path[^1], accessLevel) with { HasThumbnail = thumbnailCheck.HasThumbnail(path[^1]) });
            }
        }

        return [.. nodeItems.OrderBy(n => n.Kind).ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Creates a folder.</summary>
    /// <param name="parentId">The id of the folder to create it in.</param>
    /// <param name="name">The new folder's name.</param>
    /// <param name="userAccount">The person; they need write access to the parent.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new folder.</returns>
    /// <exception cref="ArgumentException">The name is not allowed.</exception>
    /// <exception cref="NodeNotFoundException">There is no folder with id <paramref name="parentId"/> that the person may read.</exception>
    /// <exception cref="AccessDeniedException">The person may not write to the parent.</exception>
    /// <exception cref="NameConflictException">The parent already holds a node with that name.</exception>
    public async Task<NodeItem> CreateFolderAsync(Guid parentId, string name, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var problem = NodeName.Validate(name);
        if (problem is not null)
        {
            throw new ArgumentException(problem, nameof(name));
        }

        var parentAccess = await GetAccessAsync(parentId, NodeKind.Folder, userAccount, AccessLevel.Write, cancellationToken);
        var now = _timeProvider.GetUtcNow();
        var folder = new Node(Guid.NewGuid(), parentId, parentAccess.Node.OwnerId, NodeKind.Folder, name, 0, null, now, now);
        if (!await _metadataStore.TryAddNodeAsync(folder, cancellationToken))
        {
            throw new NameConflictException($"The folder already holds a node named '{name}'.");
        }

        // A new folder has no grants of its own, so it has the parent's access.
        return NodeItem.From(folder, parentAccess.AccessLevel);
    }

    /// <summary>Returns a file the person may read.</summary>
    /// <param name="fileId">The file's id.</param>
    /// <param name="userAccount">The person; they need read access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The file.</returns>
    /// <exception cref="NodeNotFoundException">There is no file with that id that the person may read.</exception>
    public async Task<Node> GetFileAsync(Guid fileId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        return (await GetAccessAsync(fileId, NodeKind.File, userAccount, AccessLevel.Read, cancellationToken)).Node;
    }

    /// <summary>Returns a file and opens its content.</summary>
    /// <param name="fileId">The file's id.</param>
    /// <param name="userAccount">The person; they need read access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The file and its content; the caller disposes the stream.</returns>
    /// <exception cref="NodeNotFoundException">There is no file with that id that the person may read.</exception>
    public async Task<(Node File, Stream Content)> OpenFileAsync(Guid fileId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var file = await GetFileAsync(fileId, userAccount, cancellationToken);
        var content = await _blobStore.OpenReadAsync(file.BlobId!, cancellationToken);
        return (file, content);
    }

    /// <summary>
    /// Adds the file of a finished upload and removes the upload. A taken name gets a number, as in
    /// <c>report (2).pdf</c>, so a finished upload is never lost.
    /// </summary>
    /// <param name="uploadSession">The finished upload.</param>
    /// <param name="parentId">The folder the file goes into.</param>
    /// <param name="fileName">The name the file should get.</param>
    /// <param name="blobId">The id of the upload's blob.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new file.</returns>
    public async Task<Node> AddUploadedFileAsync(UploadSession uploadSession, Guid parentId, string fileName, string blobId, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        for (var attempt = 1; attempt <= NodeName.MaxAttempts; attempt++)
        {
            var name = attempt == 1 ? fileName : NodeName.WithNumber(fileName, attempt);
            var file = new Node(Guid.NewGuid(), parentId, uploadSession.OwnerId, NodeKind.File, name, uploadSession.Length, blobId, now, now);
            if (await _metadataStore.TryCompleteUploadAsync(uploadSession.Id, file, cancellationToken))
            {
                return file;
            }
        }

        throw new NameConflictException($"Found no free name for '{fileName}'.");
    }

    /// <summary>
    /// Gives a file the content of a finished upload and removes the upload. The old content's blob is
    /// deleted later by the host's cleanup, unless another node still uses it.
    /// </summary>
    /// <param name="uploadSession">The finished upload.</param>
    /// <param name="fileId">The file whose content the upload replaces.</param>
    /// <param name="blobId">The id of the upload's blob.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="false"/> if the file was removed for good while the upload ran.</returns>
    public Task<bool> TryReplaceContentAsync(UploadSession uploadSession, Guid fileId, string blobId, CancellationToken cancellationToken)
    {
        return _metadataStore.TryCompleteReplacementAsync(uploadSession.Id, fileId, blobId, uploadSession.Length, _timeProvider.GetUtcNow(), cancellationToken);
    }

    /// <summary>Returns a node with the person's access to it, which must be at least <paramref name="requiredAccessLevel"/>.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="nodeKind">The kind the node must have.</param>
    /// <param name="userAccount">The person.</param>
    /// <param name="requiredAccessLevel">The access the person needs.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The node with its path and grants.</returns>
    /// <exception cref="NodeNotFoundException">There is no such node that the person may read.</exception>
    /// <exception cref="AccessDeniedException">The person may read the node but has less than the required access.</exception>
    internal async Task<NodeAccess> GetAccessAsync(Guid nodeId, NodeKind? nodeKind, UserAccount userAccount, AccessLevel requiredAccessLevel, CancellationToken cancellationToken)
    {
        var nodeAccess = await TryGetAccessAsync(nodeId, userAccount, cancellationToken);
        if (nodeAccess is null || nodeAccess.AccessLevel < AccessLevel.Read || (nodeKind is not null && nodeAccess.Node.Kind != nodeKind))
        {
            var what = nodeKind?.ToString().ToLowerInvariant() ?? "folder or file";
            throw new NodeNotFoundException($"There is no {what} with id {nodeId}.");
        }

        if (nodeAccess.AccessLevel < requiredAccessLevel)
        {
            throw new AccessDeniedException($"You need {requiredAccessLevel} access to '{nodeAccess.Node.Name}' for this.");
        }

        return nodeAccess;
    }

    private async Task<NodeAccess?> TryGetAccessAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var metadata = _metadataStore;
        var path = await metadata.GetPathAsync(nodeId, cancellationToken);
        if (path.Count == 0)
        {
            return null;
        }

        var grants = path[^1].OwnerId == userAccount.Id ? [] : await metadata.GetGrantsAsync([.. path.Select(n => n.Id)], cancellationToken);
        return new NodeAccess(path, grants, AccessResolver.Resolve(path, grants, userAccount));
    }
}
