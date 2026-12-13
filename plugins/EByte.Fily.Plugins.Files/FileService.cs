using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Uploads;

namespace EByte.Fily.Plugins.Files;

/// <summary>Reads and changes the file tree through the stores that plug-ins provide.</summary>
public sealed class FileService
{
    private const int MaxNameAttempts = 1000;

    private readonly IFilyStores _filyStores;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the service.</summary>
    /// <param name="filyStores">The stores.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    public FileService(IFilyStores filyStores, TimeProvider timeProvider)
    {
        _filyStores = filyStores;
        _timeProvider = timeProvider;
    }

    /// <summary>Returns the root folder.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The root folder.</returns>
    public Task<Node> GetRootAsync(CancellationToken cancellationToken)
    {
        return _filyStores.Metadata.GetOrCreateRootAsync(cancellationToken);
    }

    /// <summary>Returns a folder.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The folder.</returns>
    /// <exception cref="NodeNotFoundException">There is no folder with that id.</exception>
    public Task<Node> GetFolderAsync(Guid folderId, CancellationToken cancellationToken)
    {
        return GetNodeAsync(folderId, NodeKind.Folder, cancellationToken);
    }

    /// <summary>Returns the nodes in a folder, folders first, then by name.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The folder's children.</returns>
    /// <exception cref="NodeNotFoundException">There is no folder with that id.</exception>
    public async Task<IReadOnlyList<Node>> GetChildrenAsync(Guid folderId, CancellationToken cancellationToken)
    {
        await GetFolderAsync(folderId, cancellationToken);
        var nodes = await _filyStores.Metadata.GetChildrenAsync(folderId, cancellationToken);
        return [.. nodes.OrderBy(n => n.Kind).ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Creates a folder.</summary>
    /// <param name="parentId">The id of the folder to create it in.</param>
    /// <param name="name">The new folder's name.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new folder.</returns>
    /// <exception cref="ArgumentException">The name is not allowed.</exception>
    /// <exception cref="NodeNotFoundException">There is no folder with id <paramref name="parentId"/>.</exception>
    /// <exception cref="NameConflictException">The parent already holds a node with that name.</exception>
    public async Task<Node> CreateFolderAsync(Guid parentId, string name, CancellationToken cancellationToken)
    {
        var problem = NodeName.Validate(name);
        if (problem is not null)
        {
            throw new ArgumentException(problem, nameof(name));
        }

        await GetFolderAsync(parentId, cancellationToken);
        var now = _timeProvider.GetUtcNow();
        var folder = new Node(Guid.NewGuid(), parentId, NodeKind.Folder, name, 0, null, now, now);
        if (!await _filyStores.Metadata.TryAddNodeAsync(folder, cancellationToken))
        {
            throw new NameConflictException($"The folder already holds a node named '{name}'.");
        }

        return folder;
    }

    /// <summary>Returns a file and opens its content.</summary>
    /// <param name="fileId">The file's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The file and its content; the caller disposes the stream.</returns>
    /// <exception cref="NodeNotFoundException">There is no file with that id.</exception>
    public async Task<(Node File, Stream Content)> OpenFileAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await GetNodeAsync(fileId, NodeKind.File, cancellationToken);
        var content = await _filyStores.Blobs.OpenReadAsync(file.BlobId!, cancellationToken);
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
        for (var attempt = 1; attempt <= MaxNameAttempts; attempt++)
        {
            var name = attempt == 1 ? fileName : NodeName.WithNumber(fileName, attempt);
            var file = new Node(Guid.NewGuid(), parentId, NodeKind.File, name, uploadSession.Length, blobId, now, now);
            if (await _filyStores.Metadata.TryCompleteUploadAsync(uploadSession.Id, file, cancellationToken))
            {
                return file;
            }
        }

        throw new NameConflictException($"Found no free name for '{fileName}'.");
    }

    private async Task<Node> GetNodeAsync(Guid nodeId, NodeKind nodeKind, CancellationToken cancellationToken)
    {
        var node = await _filyStores.Metadata.GetNodeAsync(nodeId, cancellationToken);
        if (node is null || node.Kind != nodeKind)
        {
            throw new NodeNotFoundException($"There is no {nodeKind.ToString().ToLowerInvariant()} with id {nodeId}.");
        }

        return node;
    }
}
