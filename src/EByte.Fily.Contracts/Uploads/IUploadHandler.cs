namespace EByte.Fily.Contracts.Uploads;

/// <summary>
/// Decides what a resumable upload becomes. The host runs the tus protocol and stores the bytes;
/// exactly one plug-in (the files plug-in) checks new uploads and turns finished ones into files.
/// </summary>
public interface IUploadHandler
{
    /// <summary>Checks the metadata of a new upload before any byte is stored.</summary>
    /// <param name="metadata">The upload's metadata, decoded as UTF-8.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Why the upload is refused; <see langword="null"/> to accept it.</returns>
    Task<string?> ValidateAsync(IReadOnlyDictionary<string, string> metadata, CancellationToken cancellationToken);

    /// <summary>
    /// Turns a finished upload into its result and removes the upload session, in one step through
    /// <see cref="Metadata.IMetadataStore.TryCompleteUploadAsync"/>.
    /// </summary>
    /// <param name="uploadSession">The finished upload.</param>
    /// <param name="metadata">The upload's metadata, decoded as UTF-8.</param>
    /// <param name="blobId">The id of the blob that holds the upload's bytes.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the upload is done.</returns>
    Task CompleteAsync(UploadSession uploadSession, IReadOnlyDictionary<string, string> metadata, string blobId, CancellationToken cancellationToken);
}
