using EByte.Fily.Contracts.Uploads;

namespace EByte.Fily.Contracts.Metadata;

/// <summary>
/// Stores the file tree and the unfinished uploads. Exactly one plug-in provides it; every pod of a
/// deployment uses the same store.
/// </summary>
public interface IMetadataStore
{
    /// <summary>Returns the root folder, creating it on first use.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The root folder.</returns>
    Task<Node> GetOrCreateRootAsync(CancellationToken cancellationToken);

    /// <summary>Returns a node by id.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The node, or <see langword="null"/> if there is none with that id.</returns>
    Task<Node?> GetNodeAsync(Guid nodeId, CancellationToken cancellationToken);

    /// <summary>Returns the nodes in a folder, in no particular order.</summary>
    /// <param name="parentId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The folder's children; empty for an empty or unknown folder.</returns>
    Task<IReadOnlyList<Node>> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken);

    /// <summary>Adds a node unless its parent already holds a node with the same name.</summary>
    /// <param name="node">The node to add; its parent must exist.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="false"/> if the name is taken (compared case-insensitively).</returns>
    Task<bool> TryAddNodeAsync(Node node, CancellationToken cancellationToken);

    /// <summary>Records a new upload.</summary>
    /// <param name="uploadSession">The upload.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the upload is stored.</returns>
    Task AddUploadSessionAsync(UploadSession uploadSession, CancellationToken cancellationToken);

    /// <summary>Returns an unfinished upload by id.</summary>
    /// <param name="uploadSessionId">The upload's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The upload, or <see langword="null"/> if there is none (never started, finished or removed).</returns>
    Task<UploadSession?> GetUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken);

    /// <summary>Removes an unfinished upload. Removing one that does not exist does nothing.</summary>
    /// <param name="uploadSessionId">The upload's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the upload is removed.</returns>
    Task RemoveUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken);

    /// <summary>
    /// Finishes an upload in one step: adds the file node and removes the upload, unless the
    /// file's name is taken in its folder, in which case nothing changes.
    /// </summary>
    /// <param name="uploadSessionId">The upload's id.</param>
    /// <param name="fileNode">The file node to add.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="false"/> if the name is taken.</returns>
    Task<bool> TryCompleteUploadAsync(Guid uploadSessionId, Node fileNode, CancellationToken cancellationToken);
}
