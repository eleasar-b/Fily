using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Storage;

/// <summary>
/// Stores file content as immutable blobs. Exactly one plug-in provides it; every pod of a
/// deployment uses the same store. A blob is written by an upload that any pod can continue.
/// </summary>
[FilyRole("Fily.BlobStore", "Blob store", RoleCardinality.ExactlyOne, Description = "Keeps the content of files.")]
public interface IBlobStore
{
    /// <summary>Starts an upload of a new blob.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The upload's id.</returns>
    Task<string> StartUploadAsync(CancellationToken cancellationToken);

    /// <summary>Returns how many bytes of an upload are stored durably, also after it was completed.</summary>
    /// <param name="uploadId">The upload's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The number of bytes stored so far.</returns>
    Task<long> GetUploadedLengthAsync(string uploadId, CancellationToken cancellationToken);

    /// <summary>
    /// Appends <paramref name="content"/> to an upload. Bytes read before a failure or a
    /// cancellation stay stored, so a client can resume from <see cref="GetUploadedLengthAsync"/>.
    /// </summary>
    /// <param name="uploadId">The upload's id.</param>
    /// <param name="content">The bytes to append, read to its end.</param>
    /// <param name="maxLength">The most bytes this call may append.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The number of bytes appended.</returns>
    /// <exception cref="InvalidDataException"><paramref name="content"/> holds more than <paramref name="maxLength"/> bytes; the bytes up to the limit stay stored.</exception>
    Task<long> AppendAsync(string uploadId, Stream content, long maxLength, CancellationToken cancellationToken);

    /// <summary>
    /// Turns a finished upload into a blob. Calling it again for the same upload, for example after
    /// a pod died right after the first call, returns the same blob id and changes nothing.
    /// </summary>
    /// <param name="uploadId">The upload's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The blob's id.</returns>
    Task<string> CompleteUploadAsync(string uploadId, CancellationToken cancellationToken);

    /// <summary>Discards an unfinished upload and its bytes. Aborting an unknown upload does nothing.</summary>
    /// <param name="uploadId">The upload's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the upload is discarded.</returns>
    Task AbortUploadAsync(string uploadId, CancellationToken cancellationToken);

    /// <summary>Opens a blob for reading.</summary>
    /// <param name="blobId">The blob's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A readable stream of the blob's content; the caller disposes it.</returns>
    /// <exception cref="FileNotFoundException">There is no blob with that id.</exception>
    Task<Stream> OpenReadAsync(string blobId, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a blob. Deleting one that does not exist does nothing. Only the host's cleanup calls it, once
    /// no node has used the blob for a while.
    /// </summary>
    /// <param name="blobId">The blob's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the blob is deleted.</returns>
    Task DeleteAsync(string blobId, CancellationToken cancellationToken);
}
