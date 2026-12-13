using System.Text;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Host.Files;
using tusdotnet.Interfaces;
using tusdotnet.Models;

namespace EByte.Fily.Host.Uploads;

/// <summary>
/// The tus store of the host. It keeps no state of its own: the upload sessions live in the
/// metadata store and the bytes in the blob store, so any pod can continue any upload. A tus file
/// id is an upload session's id.
/// </summary>
internal sealed class FilyTusStore : ITusStore, ITusCreationStore, ITusTerminationStore
{
    /// <summary>The metadata key of the file's name.</summary>
    public const string FileNameKey = "filename";

    /// <summary>The metadata key of the target folder's id; the root folder if it is missing.</summary>
    public const string ParentIdKey = "parentId";

    private readonly FilyStores _filyStores;
    private readonly FileService _fileService;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the store.</summary>
    /// <param name="filyStores">The stores.</param>
    /// <param name="fileService">Adds the files of finished uploads.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    public FilyTusStore(FilyStores filyStores, FileService fileService, TimeProvider timeProvider)
    {
        _filyStores = filyStores;
        _fileService = fileService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<string> CreateFileAsync(long uploadLength, string metadata, CancellationToken cancellationToken)
    {
        var metadataByKey = Metadata.Parse(metadata);
        var fileName = metadataByKey.TryGetValue(FileNameKey, out var fileNameMetadata) ? fileNameMetadata.GetString(Encoding.UTF8) : null;
        var problem = NodeName.Validate(fileName);
        if (problem is not null)
        {
            throw new TusStoreException($"Metadata '{FileNameKey}': {problem}");
        }

        Guid parentId;
        if (!metadataByKey.TryGetValue(ParentIdKey, out var parentIdMetadata))
        {
            parentId = (await _fileService.GetRootAsync(cancellationToken)).Id;
        }
        else if (!Guid.TryParse(parentIdMetadata.GetString(Encoding.UTF8), out parentId))
        {
            throw new TusStoreException($"Metadata '{ParentIdKey}' is not a folder id.");
        }

        try
        {
            await _fileService.GetFolderAsync(parentId, cancellationToken);
        }
        catch (NodeNotFoundException ex)
        {
            throw new TusStoreException(ex.Message);
        }

        var blobUploadId = await _filyStores.Blobs.StartUploadAsync(cancellationToken);
        var uploadSession = new UploadSession(Guid.NewGuid(), parentId, fileName!, uploadLength, blobUploadId, metadata, _timeProvider.GetUtcNow());
        await _filyStores.Metadata.AddUploadSessionAsync(uploadSession, cancellationToken);
        return ToFileId(uploadSession.Id);
    }

    /// <inheritdoc />
    public async Task<bool> FileExistAsync(string fileId, CancellationToken cancellationToken)
    {
        return await FindAsync(fileId, cancellationToken) is not null;
    }

    /// <inheritdoc />
    public async Task<long?> GetUploadLengthAsync(string fileId, CancellationToken cancellationToken)
    {
        return (await FindAsync(fileId, cancellationToken))?.Length;
    }

    /// <inheritdoc />
    public async Task<long> GetUploadOffsetAsync(string fileId, CancellationToken cancellationToken)
    {
        var uploadSession = await FindAsync(fileId, cancellationToken);
        return uploadSession is null ? 0 : await _filyStores.Blobs.GetUploadedLengthAsync(uploadSession.BlobUploadId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> GetUploadMetadataAsync(string fileId, CancellationToken cancellationToken)
    {
        return (await FindAsync(fileId, cancellationToken))?.Metadata ?? string.Empty;
    }

    /// <inheritdoc />
    public async Task<long> AppendDataAsync(string fileId, Stream stream, CancellationToken cancellationToken)
    {
        var uploadSession = await RequireAsync(fileId, cancellationToken);
        var blobs = _filyStores.Blobs;
        var offset = await blobs.GetUploadedLengthAsync(uploadSession.BlobUploadId, cancellationToken);
        try
        {
            return await blobs.AppendAsync(uploadSession.BlobUploadId, stream, uploadSession.Length - offset, cancellationToken);
        }
        catch (InvalidDataException ex)
        {
            throw new TusStoreException(ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task DeleteFileAsync(string fileId, CancellationToken cancellationToken)
    {
        var uploadSession = await RequireAsync(fileId, cancellationToken);
        await _filyStores.Metadata.RemoveUploadSessionAsync(uploadSession.Id, cancellationToken);
        await _filyStores.Blobs.AbortUploadAsync(uploadSession.BlobUploadId, cancellationToken);
    }

    /// <summary>Turns a finished upload into a file in its folder.</summary>
    /// <param name="fileId">The tus file id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new file.</returns>
    public async Task<Node> CompleteAsync(string fileId, CancellationToken cancellationToken)
    {
        var uploadSession = await RequireAsync(fileId, cancellationToken);
        var blobId = await _filyStores.Blobs.CompleteUploadAsync(uploadSession.BlobUploadId, cancellationToken);
        return await _fileService.AddUploadedFileAsync(uploadSession, blobId, cancellationToken);
    }

    private static string ToFileId(Guid uploadSessionId)
    {
        return uploadSessionId.ToString("N");
    }

    private async Task<UploadSession?> FindAsync(string fileId, CancellationToken cancellationToken)
    {
        return Guid.TryParseExact(fileId, "N", out var uploadSessionId)
            ? await _filyStores.Metadata.GetUploadSessionAsync(uploadSessionId, cancellationToken)
            : null;
    }

    private async Task<UploadSession> RequireAsync(string fileId, CancellationToken cancellationToken)
    {
        return await FindAsync(fileId, cancellationToken)
            ?? throw new TusStoreException($"There is no upload with id {fileId}.");
    }
}
