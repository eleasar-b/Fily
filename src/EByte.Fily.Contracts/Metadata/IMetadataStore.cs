using EByte.Fily.Contracts.Sharing;
using EByte.Fily.Contracts.Uploads;

namespace EByte.Fily.Contracts.Metadata;

/// <summary>
/// Stores the file tree, its grants and share links, and the unfinished uploads. Exactly one plug-in provides it; every pod of a
/// deployment uses the same store.
/// </summary>
public interface IMetadataStore
{
    /// <summary>
    /// Returns an account's home folder, the root of its space, creating it on first use. Two pods
    /// that create it at once get the same folder.
    /// </summary>
    /// <param name="ownerId">The account's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The home folder.</returns>
    Task<Node> GetOrCreateHomeAsync(Guid ownerId, CancellationToken cancellationToken);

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

    /// <summary>Returns a node and the folders above it.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The home folder first and the node last; empty if there is no node with that id.</returns>
    Task<IReadOnlyList<Node>> GetPathAsync(Guid nodeId, CancellationToken cancellationToken);

    /// <summary>Returns nodes and all folders above them, in one step.</summary>
    /// <param name="nodeIds">The nodes' ids.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Each node and folder once, in no particular order; unknown ids are left out.</returns>
    Task<IReadOnlyList<Node>> GetNodesWithAncestorsAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken);

    /// <summary>Adds a node unless its parent already holds a node with the same name.</summary>
    /// <param name="node">The node to add; its parent must exist.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="false"/> if the name is taken (compared case-insensitively).</returns>
    Task<bool> TryAddNodeAsync(Node node, CancellationToken cancellationToken);

    /// <summary>
    /// Records a new upload unless it does not fit into its owner's quota. The files of the owner
    /// and their unfinished uploads active within <see cref="UploadSession.Lifetime"/> before
    /// <see cref="UploadSession.Created"/> count, so an abandoned upload stops counting once it can no
    /// longer be continued. The check and the insert are one step across all pods.
    /// </summary>
    /// <param name="uploadSession">The upload.</param>
    /// <param name="quotaBytes">The quota of <see cref="UploadSession.OwnerId"/>; <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="false"/> if the upload does not fit.</returns>
    Task<bool> TryAddUploadSessionAsync(UploadSession uploadSession, long? quotaBytes, CancellationToken cancellationToken);

    /// <summary>Returns an unfinished upload by id.</summary>
    /// <param name="uploadSessionId">The upload's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The upload, or <see langword="null"/> if there is none (never started, finished or removed).</returns>
    Task<UploadSession?> GetUploadSessionAsync(Guid uploadSessionId, CancellationToken cancellationToken);

    /// <summary>Sets an unfinished upload's <see cref="UploadSession.LastActivity"/>. Does nothing if it does not exist.</summary>
    /// <param name="uploadSessionId">The upload's id.</param>
    /// <param name="lastActivity">The time to set.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the time is saved.</returns>
    Task TouchUploadSessionAsync(Guid uploadSessionId, DateTimeOffset lastActivity, CancellationToken cancellationToken);

    /// <summary>Returns unfinished uploads that have had no activity since a given time.</summary>
    /// <param name="idleSince">Uploads whose <see cref="UploadSession.LastActivity"/> is at or before this time count.</param>
    /// <param name="limit">The most uploads to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The uploads, oldest activity first.</returns>
    Task<IReadOnlyList<UploadSession>> GetIdleUploadSessionsAsync(DateTimeOffset idleSince, int limit, CancellationToken cancellationToken);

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

    /// <summary>Returns the bytes each account's files use.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The used bytes by account id; accounts without files are left out.</returns>
    Task<IReadOnlyDictionary<Guid, long>> GetUsedBytesAsync(CancellationToken cancellationToken);

    /// <summary>Returns the grants on nodes.</summary>
    /// <param name="nodeIds">The nodes' ids.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The grants, in no particular order.</returns>
    Task<IReadOnlyList<Grant>> GetGrantsAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken);

    /// <summary>Adds a grant, or changes the level of the grant the principal already has on the node.</summary>
    /// <param name="grant">The grant; its node must exist.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the grant is stored.</returns>
    Task SetGrantAsync(Grant grant, CancellationToken cancellationToken);

    /// <summary>Removes a principal's grant on a node. Removing one that does not exist does nothing.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="principalKind">Whether <paramref name="principalId"/> is a person or a group.</param>
    /// <param name="principalId">The person's account id (as text) or the group's name.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the grant is removed.</returns>
    Task RemoveGrantAsync(Guid nodeId, PrincipalKind principalKind, string principalId, CancellationToken cancellationToken);

    /// <summary>Returns the nodes with a grant to a person or to any of the groups.</summary>
    /// <param name="userId">The person's account id.</param>
    /// <param name="groups">The person's groups.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The nodes, in no particular order.</returns>
    Task<IReadOnlyList<Node>> GetGrantedNodesAsync(Guid userId, IReadOnlyCollection<string> groups, CancellationToken cancellationToken);

    /// <summary>Returns a share link by its token.</summary>
    /// <param name="token">The link's token, compared exactly.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The link, or <see langword="null"/> if there is none with that token.</returns>
    Task<ShareLink?> GetShareLinkAsync(string token, CancellationToken cancellationToken);

    /// <summary>Returns the share links of nodes.</summary>
    /// <param name="nodeIds">The nodes' ids.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The links, in no particular order; nodes without one are left out.</returns>
    Task<IReadOnlyList<ShareLink>> GetShareLinksAsync(IReadOnlyCollection<Guid> nodeIds, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a node's share link or, if the node has one, changes its <see cref="ShareLink.Expires"/> and
    /// <see cref="ShareLink.PasswordHash"/>; the stored token, creator and creation time then stay. One step
    /// across all pods.
    /// </summary>
    /// <param name="shareLink">The link; its node must exist.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The link as stored.</returns>
    Task<ShareLink> SetShareLinkAsync(ShareLink shareLink, CancellationToken cancellationToken);

    /// <summary>Removes a node's share link. Removing one that does not exist does nothing.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the link is removed.</returns>
    Task RemoveShareLinkAsync(Guid nodeId, CancellationToken cancellationToken);
}
