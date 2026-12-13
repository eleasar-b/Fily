using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Uploads;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A metadata store in memory, for tests.</summary>
internal sealed class InMemoryMetadataStore : IMetadataStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Node> _nodes = [];
    private readonly Dictionary<Guid, UploadSession> _uploadSessions = [];

    /// <summary>Gets or sets whether the next <see cref="TryCompleteUploadAsync"/> fails, as if the database were gone.</summary>
    public bool FailNextCompletion { get; set; }

    public Task<Node> GetOrCreateRootAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var root = _nodes.Values.FirstOrDefault(n => n.ParentId is null);
            if (root is null)
            {
                root = new Node(Guid.NewGuid(), null, NodeKind.Folder, string.Empty, 0, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
                _nodes.Add(root.Id, root);
            }

            return Task.FromResult(root);
        }
    }

    public Task<Node?> GetNodeAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_nodes.GetValueOrDefault(nodeId));
        }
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

    public Task AddUploadSessionAsync(UploadSession uploadSession, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _uploadSessions.Add(uploadSession.Id, uploadSession);
            return Task.CompletedTask;
        }
    }

    public Task<UploadSession?> GetUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(_uploadSessions.GetValueOrDefault(uploadSessionId));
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
