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

    public Task<IReadOnlyList<Node>> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<Node>>([.. _nodes.Values.Where(n => n.ParentId == parentId)]);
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

    private bool TryAdd(Node node)
    {
        if (_nodes.Values.Any(n => n.ParentId == node.ParentId && string.Equals(n.Name, node.Name, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        _nodes.Add(node.Id, node);
        return true;
    }
}
