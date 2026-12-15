using System.Text;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Uploads;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Users;
using tusdotnet.Extensions.Store;
using tusdotnet.Interfaces;
using tusdotnet.Models;

namespace EByte.Fily.Host.Uploads;

/// <summary>
/// The tus store of the host. It keeps no state of its own: the upload sessions live in the
/// metadata store and the bytes in the blob store, so any pod can continue any upload. A tus file
/// id is an upload session's id. What an upload becomes is up to the <see cref="IUploadHandler"/>.
/// There is one store per request: it sees only the uploads of the person who sent the request.
/// </summary>
internal sealed class FilyTusStore : ITusStore, ITusCreationStore, ITusTerminationStore
{
    private readonly FilyStores _filyStores;
    private readonly TimeProvider _timeProvider;
    private readonly QuotaPolicy _quotaPolicy;
    private readonly UserAccount _userAccount;

    /// <summary>Creates the store for a request.</summary>
    /// <param name="filyStores">The stores and the upload handler.</param>
    /// <param name="timeProvider">The clock for creation times.</param>
    /// <param name="quotaPolicy">Decides how much storage the uploads' owners may use.</param>
    /// <param name="userAccount">The person who sent the request.</param>
    public FilyTusStore(FilyStores filyStores, TimeProvider timeProvider, QuotaPolicy quotaPolicy, UserAccount userAccount)
    {
        _filyStores = filyStores;
        _timeProvider = timeProvider;
        _quotaPolicy = quotaPolicy;
        _userAccount = userAccount;
    }

    /// <inheritdoc />
    public async Task<string> CreateFileAsync(long uploadLength, string metadata, CancellationToken cancellationToken)
    {
        var uploadValidation = await _filyStores.UploadHandler.ValidateAsync(Decode(metadata), _userAccount, cancellationToken);
        if (uploadValidation.Problem is not null)
        {
            throw new TusStoreException(uploadValidation.Problem);
        }

        var owner = uploadValidation.OwnerId == _userAccount.Id ? _userAccount : await _filyStores.Users.GetUserAsync(uploadValidation.OwnerId, cancellationToken)
            ?? throw new TusStoreException("The target folder's owner does not exist.");
        var blobUploadId = await _filyStores.Blobs.StartUploadAsync(cancellationToken);
        var now = _timeProvider.GetUtcNow();
        var uploadSession = new UploadSession(Guid.NewGuid(), uploadLength, blobUploadId, metadata, owner.Id, _userAccount.Id, now, now);
        // Content an upload replaces stops counting once the upload finishes, so only the growth needs room.
        var quotaBytes = _quotaPolicy.GetQuotaBytes(owner) + uploadValidation.ReplacedBytes;
        if (!await _filyStores.Metadata.TryAddUploadSessionAsync(uploadSession, quotaBytes, cancellationToken))
        {
            await _filyStores.Blobs.AbortUploadAsync(blobUploadId, cancellationToken);
            // tusdotnet answers 400 Bad Request; it keeps 413 to itself.
            throw new TusStoreException(owner.Id == _userAccount.Id
                ? "The upload does not fit into your storage quota."
                : "The upload does not fit into the storage quota of the folder's owner.");
        }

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
        await _filyStores.Metadata.TouchUploadSessionAsync(uploadSession.Id, _timeProvider.GetUtcNow(), cancellationToken);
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
        if (!Guid.TryParseExact(fileId, "N", out var uploadSessionId))
        {
            return null;
        }

        // Another person's upload does not exist for this one, and neither does an expired one: it
        // no longer counts against the quota, so finishing it would get around the quota.
        var uploadSession = await _filyStores.Metadata.GetUploadSessionAsync(uploadSessionId, cancellationToken);
        return uploadSession?.CreatedBy == _userAccount.Id && _timeProvider.GetUtcNow() - uploadSession.LastActivity < UploadSession.Lifetime
            ? uploadSession
            : null;
    }

    private async Task<UploadSession> RequireAsync(string fileId, CancellationToken cancellationToken)
    {
        return await FindAsync(fileId, cancellationToken)
            ?? throw new TusStoreException($"There is no upload with id {fileId}.");
    }
}
