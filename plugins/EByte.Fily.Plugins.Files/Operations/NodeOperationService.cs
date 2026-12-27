using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Plugins.Files.Access;

namespace EByte.Fily.Plugins.Files.Operations;

/// <summary>
/// Renames, moves, copies and deletes folders and files. Changing what a folder holds needs write access
/// to it: to the folder a node leaves, and to the folder it goes into.
/// </summary>
public sealed class NodeOperationService
{
    // shortcut: a copy runs in the request, in one transaction that holds the target owner's lock; copy bigger trees in a background job when needed.
    private const int MaxCopyNodes = 1_000_000;

    private readonly FileService _fileService;
    private readonly IMetadataStore _metadataStore;
    private readonly IUserStore _userStore;
    private readonly IQuotaPolicy _quotaPolicy;
    private readonly IClientEvents _clientEvents;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the service.</summary>
    /// <param name="fileService">Finds nodes and checks access.</param>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="userStore">The store of the people who have signed in.</param>
    /// <param name="quotaPolicy">The quota of the account a copy goes to.</param>
    /// <param name="clientEvents">Tells the owner of a copy that their storage changed.</param>
    /// <param name="timeProvider">The clock.</param>
    public NodeOperationService(FileService fileService, IMetadataStore metadataStore, IUserStore userStore, IQuotaPolicy quotaPolicy, IClientEvents clientEvents, TimeProvider timeProvider)
    {
        _fileService = fileService;
        _metadataStore = metadataStore;
        _userStore = userStore;
        _quotaPolicy = quotaPolicy;
        _clientEvents = clientEvents;
        _timeProvider = timeProvider;
    }

    /// <summary>Renames a node or moves it into another folder of the same owner's space, or both.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="parentId">The target folder's id; <see langword="null"/> to only rename.</param>
    /// <param name="name">The new name; <see langword="null"/> to keep it.</param>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the node has moved.</returns>
    /// <exception cref="ArgumentException">The name is not allowed, or the target is the node itself, below it or in another space.</exception>
    /// <exception cref="NodeNotFoundException">The node or the target folder does not exist for the person.</exception>
    /// <exception cref="AccessDeniedException">The person may not write to the node's folder or the target.</exception>
    /// <exception cref="NameConflictException">The target already holds a node with that name.</exception>
    public async Task MoveAsync(Guid nodeId, Guid? parentId, string? name, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var node = (await GetRemovableAsync(nodeId, userAccount, cancellationToken)).Node;
        name ??= node.Name;
        var problem = NodeName.Validate(name);
        if (problem is not null)
        {
            throw new ArgumentException(problem, nameof(name));
        }

        var targetId = parentId ?? node.ParentId!.Value;
        if (targetId != node.ParentId)
        {
            var target = await _fileService.GetAccessAsync(targetId, NodeKind.Folder, userAccount, AccessLevel.Write, cancellationToken);
            if (target.Node.OwnerId != node.OwnerId)
            {
                // shortcut: moves between spaces would have to move quota too; copy and delete does it for now.
                throw new ArgumentException("Folders and files can only move within one person's space; copy them instead.", nameof(parentId));
            }
        }

        var moveResult = await _metadataStore.TryMoveNodeAsync(nodeId, targetId, name, cancellationToken);
        switch (moveResult)
        {
            case MoveResult.NameTaken:
                throw new NameConflictException($"The folder already holds a node named '{name}'.");
            case MoveResult.Refused:
                throw new ArgumentException("A folder cannot move into itself or into a folder below it.", nameof(parentId));
        }
    }

    /// <summary>
    /// Copies a node, with everything below it that is not in the trash, into a folder. The copy belongs to
    /// the folder's owner and counts against their quota; grants and share links are not copied. A taken name
    /// gets a number, as in <c>report (2).pdf</c>.
    /// </summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="parentId">The target folder's id.</param>
    /// <param name="userAccount">The person; they need read access to the node.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The node is a home folder or too big to copy at once, or the target is the node itself or below it.</exception>
    /// <exception cref="NodeNotFoundException">The node or the target folder does not exist for the person.</exception>
    /// <exception cref="AccessDeniedException">The person may not write to the target.</exception>
    /// <exception cref="QuotaExceededException">The copy does not fit into the quota of the target's owner.</exception>
    public async Task<NodeItem> CopyAsync(Guid nodeId, Guid parentId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var source = (await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Read, cancellationToken)).Node;
        if (source.ParentId is null)
        {
            throw new ArgumentException("A home folder cannot be copied; copy what it holds instead.", nameof(nodeId));
        }

        var target = await _fileService.GetAccessAsync(parentId, NodeKind.Folder, userAccount, AccessLevel.Write, cancellationToken);
        if (target.Path.Any(n => n.Id == nodeId))
        {
            throw new ArgumentException("A folder cannot be copied into itself or into a folder below it.", nameof(parentId));
        }

        var owner = await _userStore.GetUserAsync(target.Node.OwnerId, cancellationToken);
        var quotaBytes = owner is null ? null : _quotaPolicy.GetQuotaBytes(owner);
        var now = _timeProvider.GetUtcNow();
        for (var attempt = 1; attempt <= NodeName.MaxAttempts; attempt++)
        {
            var name = attempt == 1 ? source.Name : NodeName.WithNumber(source.Name, attempt);
            var copyId = Guid.NewGuid();
            switch (await _metadataStore.TryCopySubtreeAsync(nodeId, parentId, copyId, name, now, quotaBytes, MaxCopyNodes, cancellationToken))
            {
                case CopyResult.Copied:
                    await _clientEvents.RaiseAsync([target.Node.OwnerId], IClientEvents.StorageChanged);
                    // A new node has no grants of its own, so it has the target's access.
                    return NodeItem.From(source with { Id = copyId, ParentId = parentId, OwnerId = target.Node.OwnerId, Name = name, Created = now }, target.AccessLevel);
                case CopyResult.QuotaExceeded:
                    throw new QuotaExceededException($"The copy of '{source.Name}' does not fit into the storage quota.");
                case CopyResult.TooLarge:
                    throw new ArgumentException($"'{source.Name}' holds more than {MaxCopyNodes} folders and files; copy its parts one by one.", nameof(nodeId));
            }
        }

        throw new NameConflictException($"Found no free name for '{source.Name}'.");
    }

    /// <summary>Moves a node to the trash, from where it can be restored until the trash is emptied.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the node is in the trash.</returns>
    /// <exception cref="ArgumentException">The node is a home folder.</exception>
    /// <exception cref="NodeNotFoundException">The node does not exist for the person.</exception>
    /// <exception cref="AccessDeniedException">The person may not write to the node's folder.</exception>
    public async Task TrashAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        await GetRemovableAsync(nodeId, userAccount, cancellationToken);
        await _metadataStore.TrashNodeAsync(nodeId, userAccount.Id, _timeProvider.GetUtcNow(), cancellationToken);
    }

    /// <summary>Returns a node that the person may take out of its folder.</summary>
    private async Task<NodeAccess> GetRemovableAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var nodeAccess = await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Read, cancellationToken);
        if (nodeAccess.Node.ParentId is null)
        {
            throw new ArgumentException("A home folder cannot be renamed, moved or deleted.", nameof(nodeId));
        }

        if (AccessResolver.Resolve(nodeAccess.Path.Take(nodeAccess.Path.Count - 1).ToList(), nodeAccess.Grants, userAccount) < AccessLevel.Write)
        {
            throw new AccessDeniedException($"You need Write access to the folder that holds '{nodeAccess.Node.Name}' for this.");
        }

        return nodeAccess;
    }
}
