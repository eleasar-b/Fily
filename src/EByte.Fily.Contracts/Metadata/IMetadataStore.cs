using EByte.Fily.Contracts.Sharing;
using EByte.Fily.Contracts.Uploads;

namespace EByte.Fily.Contracts.Metadata;

/// <summary>
/// Stores the file tree with its trash, grants and share links, the unfinished uploads and the orphaned blobs. Exactly one plug-in provides it; every pod of a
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

    /// <summary>Returns the nodes in a folder, in no particular order, those in the trash included.</summary>
    /// <param name="parentId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The folder's children; empty for an empty or unknown folder.</returns>
    Task<IReadOnlyList<Node>> GetChildrenAsync(Guid parentId, CancellationToken cancellationToken);

    /// <summary>Counts what is in folders, leaving out nodes in the trash.</summary>
    /// <param name="folderIds">The folders' ids.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The number of children per folder; empty folders and unknown ids are left out.</returns>
    Task<IReadOnlyDictionary<Guid, int>> GetChildCountsAsync(IReadOnlyCollection<Guid> folderIds, CancellationToken cancellationToken);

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

    /// <summary>
    /// Returns the nodes below a folder, not the folder itself, in no particular order. Nodes in the trash
    /// and everything below them are left out.
    /// </summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="limit">The most nodes to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The nodes; empty for an empty or unknown folder.</returns>
    Task<IReadOnlyList<Node>> GetDescendantsAsync(Guid folderId, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the files at or below the given nodes, most recently changed first. Nodes in the trash and
    /// everything below them are left out; whether a folder above a given node is in the trash is not checked.
    /// </summary>
    /// <param name="nodeIds">The folders and files to look in, such as a home folder and the nodes shared with a person.</param>
    /// <param name="limit">The most files to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Each file once, newest <see cref="Node.Modified"/> first.</returns>
    Task<IReadOnlyList<Node>> GetRecentFilesAsync(IReadOnlyCollection<Guid> nodeIds, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Finds nodes by name in a person's own space and below the nodes granted to the person or to any of
    /// the groups. Nodes in the trash, nodes below a folder in the trash and home folders are left out.
    /// </summary>
    /// <param name="userId">The person's account id.</param>
    /// <param name="groups">The person's groups.</param>
    /// <param name="text">The text the name must contain, compared case-insensitively; not a pattern.</param>
    /// <param name="limit">The most nodes to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The nodes, folders first, then by name.</returns>
    Task<IReadOnlyList<Node>> SearchNodesAsync(Guid userId, IReadOnlyCollection<string> groups, string text, int limit, CancellationToken cancellationToken);

    /// <summary>Adds a node unless its parent already holds a node with the same name.</summary>
    /// <param name="node">The node to add; its parent must exist.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="false"/> if the name is taken (compared case-insensitively).</returns>
    Task<bool> TryAddNodeAsync(Node node, CancellationToken cancellationToken);

    /// <summary>
    /// Copies a node and everything below it that is not in the trash into a folder, in one step across all
    /// pods. The copies get new ids, the target folder's owner, the creation time <paramref name="created"/> and
    /// the source's modification times and blobs; grants and share links are not copied. The copy fits only if
    /// it stays within <paramref name="maxNodes"/> nodes and within the quota of the target's owner (counted as
    /// in <see cref="TryAddUploadSessionAsync"/>). Blobs the copy uses stop being orphaned.
    /// </summary>
    /// <param name="nodeId">The id of the node to copy; it must exist and not be the target or above it.</param>
    /// <param name="parentId">The target folder's id; it must exist.</param>
    /// <param name="copyId">The id the copy of the node gets.</param>
    /// <param name="name">The name the copy of the node gets.</param>
    /// <param name="created">The creation time of all copies.</param>
    /// <param name="quotaBytes">The quota of the target's owner; <see langword="null"/> for none.</param>
    /// <param name="maxNodes">The most nodes the copy may have.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Whether the copy was added.</returns>
    Task<CopyResult> TryCopySubtreeAsync(Guid nodeId, Guid parentId, Guid copyId, string name, DateTimeOffset created, long? quotaBytes, int maxNodes, CancellationToken cancellationToken);

    /// <summary>
    /// Gives a node another folder and name, in one step across all pods.
    /// The target folder must be in the node's owner's space and must not be the node or lie below it, so the
    /// tree never gets a cycle, also when two pods move folders into each other at once.
    /// </summary>
    /// <param name="nodeId">The node's id; it must exist.</param>
    /// <param name="parentId">The target folder's id; the node's own folder to only rename it.</param>
    /// <param name="name">The node's new name.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Whether the node moved.</returns>
    Task<MoveResult> TryMoveNodeAsync(Guid nodeId, Guid parentId, string name, CancellationToken cancellationToken);

    /// <summary>
    /// Moves a node to the trash: sets <see cref="Node.Trashed"/> and <see cref="Node.TrashedBy"/>. The node keeps
    /// its folder, so it can go back there, but frees its name there. Its size keeps counting against the quota.
    /// </summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="trashedBy">The account that moves it.</param>
    /// <param name="trashed">When it moves.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the node is in the trash.</returns>
    Task TrashNodeAsync(Guid nodeId, Guid trashedBy, DateTimeOffset trashed, CancellationToken cancellationToken);

    /// <summary>Takes a node out of the trash, back into its folder, unless the name is taken there.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="name">The name it gets back, usually its own.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="false"/> if the name is taken (compared case-insensitively).</returns>
    Task<bool> TryRestoreNodeAsync(Guid nodeId, string name, CancellationToken cancellationToken);

    /// <summary>Returns the trashed nodes that a person owns or moved to the trash.</summary>
    /// <param name="userId">The person's account id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The nodes with <see cref="Node.Trashed"/> set, in no particular order.</returns>
    Task<IReadOnlyList<Node>> GetTrashAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Returns nodes that have been in the trash since before a given time.</summary>
    /// <param name="trashedBefore">Nodes trashed at or before this time count.</param>
    /// <param name="limit">The most nodes to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The nodes, oldest first.</returns>
    Task<IReadOnlyList<Node>> GetExpiredTrashAsync(DateTimeOffset trashedBefore, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a node and everything below it for good, with their grants and share links. Blobs that no
    /// other node uses become orphaned for <see cref="GetOrphanedBlobsAsync"/>. Removing an unknown node does nothing.
    /// </summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="orphaned">The time to record for the blobs that become orphaned.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the nodes are removed.</returns>
    Task RemoveNodeAsync(Guid nodeId, DateTimeOffset orphaned, CancellationToken cancellationToken);

    /// <summary>Returns blobs that became orphaned before a given time and that no node uses.</summary>
    /// <param name="orphanedBefore">Blobs orphaned at or before this time count.</param>
    /// <param name="limit">The most blobs to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The blobs' ids, oldest first.</returns>
    Task<IReadOnlyList<string>> GetOrphanedBlobsAsync(DateTimeOffset orphanedBefore, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets an orphaned blob once it is deleted. Its thumbnail's blob, if any, becomes orphaned in turn.
    /// Forgetting an unknown one does nothing.
    /// </summary>
    /// <param name="blobId">The blob's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the blob is forgotten.</returns>
    Task RemoveOrphanedBlobAsync(string blobId, CancellationToken cancellationToken);

    /// <summary>Returns the thumbnail recorded for a blob.</summary>
    /// <param name="blobId">The id of the blob the thumbnail shows.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The thumbnail, or null if none is recorded yet.</returns>
    Task<BlobThumbnail?> GetThumbnailAsync(string blobId, CancellationToken cancellationToken);

    /// <summary>
    /// Records a blob's thumbnail, in place of the one recorded before, whose blob becomes orphaned. Nothing
    /// is recorded once no node uses the blob any more; the caller then deletes the thumbnail's blob.
    /// </summary>
    /// <param name="blobThumbnail">The thumbnail.</param>
    /// <param name="orphaned">The time to record for the replaced thumbnail's blob.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>True if the thumbnail was recorded.</returns>
    Task<bool> SetThumbnailAsync(BlobThumbnail blobThumbnail, DateTimeOffset orphaned, CancellationToken cancellationToken);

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

    /// <summary>
    /// Finishes an upload that replaces a file's content, in one step: removes the upload, gives the file
    /// the new blob, size and modification time, and records the old blob as orphaned unless another node uses it.
    /// </summary>
    /// <param name="uploadSessionId">The upload's id.</param>
    /// <param name="fileId">The id of the file to replace.</param>
    /// <param name="blobId">The id of the upload's blob.</param>
    /// <param name="size">The new content's size in bytes.</param>
    /// <param name="modified">When the content was replaced; also when the old blob became orphaned.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="false"/> if there is no such file any more; then nothing changes.</returns>
    Task<bool> TryCompleteReplacementAsync(Guid uploadSessionId, Guid fileId, string blobId, long size, DateTimeOffset modified, CancellationToken cancellationToken);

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

    /// <summary>Returns the share links a person created.</summary>
    /// <param name="createdBy">The person's account id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The links, in no particular order.</returns>
    Task<IReadOnlyList<ShareLink>> GetShareLinksCreatedByAsync(Guid createdBy, CancellationToken cancellationToken);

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
