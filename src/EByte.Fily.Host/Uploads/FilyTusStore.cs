using System.Text;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Host.Hosting;
using tusdotnet.Extensions.Store;
using tusdotnet.Interfaces;
using tusdotnet.Models;

namespace EByte.Fily.Host.Uploads;

/// <summary>
/// The tus store of the host. It keeps no state of its own: the upload sessions live in the
/// metadata store and the bytes in the blob store, so any pod can continue any upload. A tus file
/// id is an upload session's id. What an upload becomes is up to the <see cref="IUploadHandler"/>.
/// </summary>
internal sealed class FilyTusStore : ITusStore, ITusCreationStore, ITusTerminationStore
{
    private readonly FilyStores _filyStores;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the store.</summary>
    /// <param name="filyStores">The stores and the upload handler.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    public FilyTusStore(FilyStores filyStores, TimeProvider timeProvider)
    {
        _filyStores = filyStores;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<string> CreateFileAsync(long uploadLength, string metadata, CancellationToken cancellationToken)
    {
        var problem = await _filyStores.UploadHandler.ValidateAsync(Decode(metadata), cancellationToken);
        if (problem is not null)
        {
            throw new TusStoreException(problem);
        }

        var blobUploadId = await _filyStores.Blobs.StartUploadAsync(cancellationToken);
        var uploadSession = new UploadSession(Guid.NewGuid(), uploadLength, blobUploadId, metadata, _timeProvider.GetUtcNow());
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
        if (uploadSession is null)
        {
            return 0;
        }

        var offset = await _filyStores.Blobs.GetUploadedLengthAsync(uploadSession.BlobUploadId, cancellationToken);
        if (offset == uploadSession.Length)
        {
            // All bytes are there but the upload is not finished: an earlier completion was cut off
            // (pod died, database gone). Finish it now; a client checks the offset before it resumes.
            await CompleteAsync(fileId, CancellationToken.None);
        }

        return offset;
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
        // Stop writing as soon as the upload's lease is lost: another pod may own the upload now.
        using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stream.GetFileLockLostToken());
        try
        {
            return await blobs.AppendAsync(uploadSession.BlobUploadId, stream, uploadSession.Length - offset, cancellationTokenSource.Token);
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

    /// <summary>
    /// Hands a finished upload to the upload handler. Safe to call again: an upload that is already
    /// finished has no session any more and is left alone.
    /// </summary>
    /// <param name="fileId">The tus file id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the upload is done.</returns>
    public async Task CompleteAsync(string fileId, CancellationToken cancellationToken)
    {
        var uploadSession = await FindAsync(fileId, cancellationToken);
        if (uploadSession is null)
        {
            return;
        }

        var blobId = await _filyStores.Blobs.CompleteUploadAsync(uploadSession.BlobUploadId, cancellationToken);
        await _filyStores.UploadHandler.CompleteAsync(uploadSession, Decode(uploadSession.Metadata), blobId, cancellationToken);
    }

    private static Dictionary<string, string> Decode(string metadata)
    {
        return Metadata.Parse(metadata).ToDictionary(p => p.Key, p => p.Value.GetString(Encoding.UTF8));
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
