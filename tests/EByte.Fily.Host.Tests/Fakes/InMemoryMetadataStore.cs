using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Sharing;
using EByte.Fily.Contracts.Uploads;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A metadata store in memory, for tests.</summary>
internal sealed class InMemoryMetadataStore : IMetadataStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Node> _nodes = [];
    private readonly Dictionary<Guid, UploadSession> _uploadSessions = [];
    private readonly List<Grant> _grants = [];
    private readonly Dictionary<Guid, ShareLink> _shareLinks = [];
    private readonly Dictionary<string, DateTimeOffset> _orphanedBlobs = [];
    private readonly Dictionary<string, BlobThumbnail> _thumbnails = [];

    /// <summary>Gets or sets whether the next <see cref="TryCompleteUploadAsync"/> fails, as if the database were gone.</summary>
    public bool FailNextCompletion { get; set; }

    public Task<Node> GetOrCreateHomeAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var home = _nodes.Values.FirstOrDefault(n => n.ParentId is null && n.OwnerId == ownerId);
            if (home is null)
            {
                home = new Node(Guid.NewGuid(), null, ownerId, NodeKind.Folder, string.Empty, 0, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
                _nodes.Add(home.Id, home);
            }

            return Task.FromResult(home);
        }
    }

    public Task<Node?> GetNodeAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_nodes.GetValueOrDefault(nodeId));
        }
    }

    public Task<IReadOnlyList<Node>> GetPathAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var path = new List<Node>();
            for (var node = _nodes.GetValueOrDefault(nodeId); node is not null; node = node.ParentId is { } parentId ? _nodes[parentId] : null)
            {
                path.Insert(0, node);
            }

            return Task.FromResult<IReadOnlyList<Node>>(path);
        }
    }

    public async Task<IReadOnlyList<Node>> GetNodesWithAncestorsAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken)
    {
        var nodes = new List<Node>();
        foreach (var nodeId in nodeIds)
        {
            nodes.AddRange(await GetPathAsync(nodeId, cancellationToken));
        }

        return [.. nodes.DistinctBy(n => n.Id)];
    }

    public Task<IReadOnlyList<Node>> GetDescendantsAsync(Guid folderId, int limit, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var descendants = new List<Node>();
            var queue = new Queue<Guid>([folderId]);
            while (queue.TryDequeue(out var parentId) && descendants.Count < limit)
            {
                foreach (var child in _nodes.Values.Where(n => n.ParentId == parentId && n.Trashed is null).Take(limit - descendants.Count))
                {
                    descendants.Add(child);
                    queue.Enqueue(child.Id);
                }
            }

            return Task.FromResult<IReadOnlyList<Node>>(descendants);
        }
    }

    public Task<IReadOnlyList<Node>> GetRecentFilesAsync(IReadOnlyCollection<Guid> nodeIds, int limit, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var files = new Dictionary<Guid, Node>();
            var queue = new Queue<Node>(_nodes.Values.Where(n => nodeIds.Contains(n.Id) && n.Trashed is null));
            while (queue.TryDequeue(out var node))
            {
                if (node.Kind == NodeKind.File)
                {
                    files[node.Id] = node;
                }

                foreach (var child in _nodes.Values.Where(n => n.ParentId == node.Id && n.Trashed is null))
                {
                    queue.Enqueue(child);
                }
            }

            return Task.FromResult<IReadOnlyList<Node>>([.. files.Values.OrderByDescending(n => n.Modified).Take(limit)]);
        }
    }

    public async Task<IReadOnlyList<Node>> SearchNodesAsync(Guid userId, IReadOnlyCollection<string> groups, string text, int limit, CancellationToken cancellationToken)
    {
        var roots = (await GetGrantedNodesAsync(userId, groups, cancellationToken)).Append(await GetOrCreateHomeAsync(userId, cancellationToken));
        var nodes = new List<Node>();
        foreach (var root in roots.Where(n => n.Trashed is null))
        {
            nodes.AddRange((await GetDescendantsAsync(root.Id, int.MaxValue, cancellationToken)).Prepend(root));
        }

        return [.. nodes
            .DistinctBy(n => n.Id)
            .Where(n => n.ParentId is not null && n.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n.Kind)
            .ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase)
            .Take(limit)];
    }

    public Task<IReadOnlyList<Node>> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<Node>>([.. _nodes.Values.Where(n => n.ParentId == parentId)]);
        }
    }

    public Task<IReadOnlyDictionary<Guid, int>> GetChildCountsAsync(IReadOnlyCollection<Guid> folderIds, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyDictionary<Guid, int>>(_nodes.Values
                .Where(n => n.ParentId is { } parentId && folderIds.Contains(parentId) && n.Trashed is null)
                .GroupBy(n => n.ParentId!.Value)
                .ToDictionary(g => g.Key, g => g.Count()));
        }
    }

    public Task<bool> TryAddNodeAsync(Node node, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(TryAdd(node));
        }
    }

    public Task<bool> TryAddUploadSessionAsync(UploadSession uploadSession, long? quotaBytes, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var usedBytes = _nodes.Values.Where(n => n.OwnerId == uploadSession.OwnerId).Sum(n => n.Size)
                + _uploadSessions.Values.Where(u => u.OwnerId == uploadSession.OwnerId && u.LastActivity > uploadSession.Created - UploadSession.Lifetime).Sum(u => u.Length);
            if (usedBytes + uploadSession.Length > quotaBytes)
            {
                return Task.FromResult(false);
            }

            _uploadSessions.Add(uploadSession.Id, uploadSession);
            return Task.FromResult(true);
        }
    }

    public Task<UploadSession?> GetUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_uploadSessions.GetValueOrDefault(uploadSessionId));
        }
    }

    public Task TouchUploadSessionAsync(Guid uploadSessionId, DateTimeOffset lastActivity, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (_uploadSessions.TryGetValue(uploadSessionId, out var uploadSession))
            {
                _uploadSessions[uploadSessionId] = uploadSession with { LastActivity = lastActivity };
            }

            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<UploadSession>> GetIdleUploadSessionsAsync(DateTimeOffset idleSince, int limit, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<UploadSession>>([.. _uploadSessions.Values.Where(u => u.LastActivity <= idleSince).OrderBy(u => u.LastActivity).Take(limit)]);
        }
    }

    public Task RemoveUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _uploadSessions.Remove(uploadSessionId);
            return Task.CompletedTask;
        }
    }

    public Task<bool> TryCompleteUploadAsync(Guid uploadSessionId, Node fileNode, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (FailNextCompletion)
            {
                FailNextCompletion = false;
                throw new IOException("The database is gone.");
            }

            if (!TryAdd(fileNode))
            {
                return Task.FromResult(false);
            }

            _uploadSessions.Remove(uploadSessionId);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryCompleteReplacementAsync(Guid uploadSessionId, Guid fileId, string blobId, long size, DateTimeOffset modified, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (!_nodes.TryGetValue(fileId, out var file) || file.BlobId is not { } oldBlobId)
            {
                return Task.FromResult(false);
            }

            _nodes[fileId] = file with { BlobId = blobId, Size = size, Modified = modified };
            _uploadSessions.Remove(uploadSessionId);
            if (!_nodes.Values.Any(n => n.BlobId == oldBlobId))
            {
                _orphanedBlobs.TryAdd(oldBlobId, modified);
            }

            return Task.FromResult(true);
        }
    }

    public Task<IReadOnlyDictionary<Guid, long>> GetUsedBytesAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyDictionary<Guid, long>>(_nodes.Values.GroupBy(n => n.OwnerId).ToDictionary(g => g.Key, g => g.Sum(n => n.Size)));
        }
    }

    public Task<IReadOnlyList<Grant>> GetGrantsAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<Grant>>([.. _grants.Where(g => nodeIds.Contains(g.NodeId))]);
        }
    }

    public Task SetGrantAsync(Grant grant, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _grants.RemoveAll(g => g with { AccessLevel = grant.AccessLevel } == grant);
            _grants.Add(grant);
            return Task.CompletedTask;
        }
    }

    public Task RemoveGrantAsync(Guid nodeId, PrincipalKind principalKind, string principalId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _grants.RemoveAll(g => g.NodeId == nodeId && g.PrincipalKind == principalKind && g.PrincipalId == principalId);
            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<Node>> GetGrantedNodesAsync(Guid userId, IReadOnlyCollection<string> groups, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var userIdText = userId.ToString();
            return Task.FromResult<IReadOnlyList<Node>>([.. _grants
                .Where(g => g.PrincipalKind == PrincipalKind.User ? g.PrincipalId == userIdText : groups.Contains(g.PrincipalId))
                .Select(g => _nodes[g.NodeId])]);
        }
    }

    public Task<ShareLink?> GetShareLinkAsync(string token, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_shareLinks.Values.FirstOrDefault(s => s.Token == token));
        }
    }

    public Task<IReadOnlyList<ShareLink>> GetShareLinksAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<ShareLink>>([.. _shareLinks.Values.Where(s => nodeIds.Contains(s.NodeId))]);
        }
    }

    public Task<IReadOnlyList<ShareLink>> GetShareLinksCreatedByAsync(Guid createdBy, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<ShareLink>>([.. _shareLinks.Values.Where(s => s.CreatedBy == createdBy)]);
        }
    }

    public Task<ShareLink> SetShareLinkAsync(ShareLink shareLink, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var stored = _shareLinks.TryGetValue(shareLink.NodeId, out var existing)
                ? existing with { Expires = shareLink.Expires, PasswordHash = shareLink.PasswordHash }
                : shareLink;
            _shareLinks[shareLink.NodeId] = stored;
            return Task.FromResult(stored);
        }
    }

    public Task RemoveShareLinkAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _shareLinks.Remove(nodeId);
            return Task.CompletedTask;
        }
    }

    public Task<CopyResult> TryCopySubtreeAsync(
        Guid nodeId, Guid parentId, Guid copyId, string name, DateTimeOffset created, long? quotaBytes, int maxNodes, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var ownerId = _nodes[parentId].OwnerId;
            var copies = new List<Node>();
            var queue = new Queue<(Node Original, Node Copy)>();
            var top = _nodes[nodeId] with { Id = copyId, ParentId = parentId, OwnerId = ownerId, Name = name, Created = created };
            queue.Enqueue((_nodes[nodeId], top));
            while (queue.TryDequeue(out var item))
            {
                copies.Add(item.Copy);
                foreach (var child in _nodes.Values.Where(n => n.ParentId == item.Original.Id && n.Trashed is null))
                {
                    queue.Enqueue((child, child with { Id = Guid.NewGuid(), ParentId = item.Copy.Id, OwnerId = ownerId, Created = created }));
                }
            }

            var usedBytes = _nodes.Values.Where(n => n.OwnerId == ownerId).Sum(n => n.Size)
                + _uploadSessions.Values.Where(u => u.OwnerId == ownerId && u.LastActivity > created - UploadSession.Lifetime).Sum(u => u.Length);
            var copyResult = copies.Count > maxNodes ? CopyResult.TooLarge
                : usedBytes + copies.Sum(n => n.Size) > quotaBytes ? CopyResult.QuotaExceeded
                : IsNameTaken(parentId, name, copyId) ? CopyResult.NameTaken
                : CopyResult.Copied;
            if (copyResult == CopyResult.Copied)
            {
                foreach (var copy in copies)
                {
                    _nodes.Add(copy.Id, copy);
                    _orphanedBlobs.Remove(copy.BlobId ?? string.Empty);
                }
            }

            return Task.FromResult(copyResult);
        }
    }

    public Task<MoveResult> TryMoveNodeAsync(Guid nodeId, Guid parentId, string name, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var node = _nodes[nodeId];
            var target = _nodes.GetValueOrDefault(parentId);
            if (target is null || target.Kind != NodeKind.Folder || target.OwnerId != node.OwnerId || target.Id == nodeId || Descendants(nodeId).Any(n => n.Id == parentId))
            {
                return Task.FromResult(MoveResult.Refused);
            }

            if (IsNameTaken(parentId, name, nodeId))
            {
                return Task.FromResult(MoveResult.NameTaken);
            }

            _nodes[nodeId] = node with { ParentId = parentId, Name = name };
            return Task.FromResult(MoveResult.Moved);
        }
    }

    public Task TrashNodeAsync(Guid nodeId, Guid trashedBy, DateTimeOffset trashed, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _nodes[nodeId] = _nodes[nodeId] with { Trashed = trashed, TrashedBy = trashedBy };
            return Task.CompletedTask;
        }
    }

    public Task<bool> TryRestoreNodeAsync(Guid nodeId, string name, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var node = _nodes[nodeId];
            if (IsNameTaken(node.ParentId, name, nodeId))
            {
                return Task.FromResult(false);
            }

            _nodes[nodeId] = node with { Name = name, Trashed = null, TrashedBy = null };
            return Task.FromResult(true);
        }
    }

    public Task<IReadOnlyList<Node>> GetTrashAsync(Guid userId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<Node>>([.. _nodes.Values.Where(n => n.Trashed is not null && (n.OwnerId == userId || n.TrashedBy == userId))]);
        }
    }

    public Task<IReadOnlyList<Node>> GetExpiredTrashAsync(DateTimeOffset trashedBefore, int limit, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<Node>>([.. _nodes.Values.Where(n => n.Trashed <= trashedBefore).OrderBy(n => n.Trashed).Take(limit)]);
        }
    }

    public Task RemoveNodeAsync(Guid nodeId, DateTimeOffset orphaned, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (!_nodes.TryGetValue(nodeId, out var node))
            {
                return Task.CompletedTask;
            }

            List<Node> removed = [node, .. Descendants(nodeId)];
            foreach (var removedNode in removed)
            {
                _nodes.Remove(removedNode.Id);
                _grants.RemoveAll(g => g.NodeId == removedNode.Id);
                _shareLinks.Remove(removedNode.Id);
            }

            foreach (var blobId in removed.Select(n => n.BlobId).OfType<string>().Where(b => !_nodes.Values.Any(n => n.BlobId == b)))
            {
                _orphanedBlobs.TryAdd(blobId, orphaned);
            }

            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<string>> GetOrphanedBlobsAsync(DateTimeOffset orphanedBefore, int limit, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<string>>([.. _orphanedBlobs
                .Where(o => o.Value <= orphanedBefore && !_nodes.Values.Any(n => n.BlobId == o.Key))
                .OrderBy(o => o.Value)
                .Select(o => o.Key)
                .Take(limit)]);
        }
    }

    public Task RemoveOrphanedBlobAsync(string blobId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _orphanedBlobs.Remove(blobId, out var orphaned);
            if (_thumbnails.Remove(blobId, out var blobThumbnail) && blobThumbnail.ThumbnailBlobId is not null)
            {
                _orphanedBlobs.TryAdd(blobThumbnail.ThumbnailBlobId, orphaned);
            }

            return Task.CompletedTask;
        }
    }

    public Task<BlobThumbnail?> GetThumbnailAsync(string blobId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_thumbnails.GetValueOrDefault(blobId));
        }
    }

    public Task<bool> SetThumbnailAsync(BlobThumbnail blobThumbnail, DateTimeOffset orphaned, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (!_nodes.Values.Any(n => n.BlobId == blobThumbnail.BlobId))
            {
                return Task.FromResult(false);
            }

            if (_thumbnails.TryGetValue(blobThumbnail.BlobId, out var old) && old.ThumbnailBlobId is not null)
            {
                _orphanedBlobs.TryAdd(old.ThumbnailBlobId, orphaned);
            }

            _thumbnails[blobThumbnail.BlobId] = blobThumbnail;
            return Task.FromResult(true);
        }
    }

    private bool TryAdd(Node node)
    {
        if (IsNameTaken(node.ParentId, node.Name, node.Id))
        {
            return false;
        }

        _nodes.Add(node.Id, node);
        return true;
    }

    private bool IsNameTaken(Guid? parentId, string name, Guid exceptId)
    {
        return _nodes.Values.Any(n => n.Id != exceptId && n.ParentId == parentId && n.Trashed is null && string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private List<Node> Descendants(Guid nodeId)
    {
        var descendants = new List<Node>();
        var queue = new Queue<Guid>([nodeId]);
        while (queue.TryDequeue(out var parentId))
        {
            foreach (var child in _nodes.Values.Where(n => n.ParentId == parentId))
            {
                descendants.Add(child);
                queue.Enqueue(child.Id);
            }
        }

        return descendants;
    }
}
