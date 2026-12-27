using EByte.Fily.Contracts.Identity;

namespace EByte.Fily.Contracts.Uploads;

/// <summary>
/// Decides what a resumable upload becomes. The host runs the tus protocol and stores the bytes;
/// exactly one plug-in (the files plug-in) checks new uploads and turns finished ones into files.
/// </summary>
public interface IUploadHandler
{
    /// <summary>
    /// Checks a new upload before any byte is stored: its metadata, and whether the person may write
    /// where it goes. The host then checks the quota of the account the answer names.
    /// </summary>
    /// <param name="metadata">The upload's metadata, decoded as UTF-8.</param>
    /// <param name="userAccount">The person who uploads.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Whose quota the upload counts against.</returns>
    /// <exception cref="Problems.ProblemException">The upload is refused.</exception>
    Task<UploadValidation> ValidateAsync(IReadOnlyDictionary<string, string> metadata, UserAccount userAccount, CancellationToken cancellationToken);

    /// <summary>
    /// Turns a finished upload into its result and removes the upload session, in one step through
    /// <see cref="Metadata.IMetadataStore.TryCompleteUploadAsync"/>. If the result can no longer be made, for
    /// example because its folder was removed for good, the handler removes the session and deletes the blob.
    /// </summary>
    /// <param name="uploadSession">The finished upload.</param>
    /// <param name="metadata">The upload's metadata, decoded as UTF-8.</param>
    /// <param name="blobId">The id of the blob that holds the upload's bytes.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the upload is done.</returns>
    Task CompleteAsync(UploadSession uploadSession, IReadOnlyDictionary<string, string> metadata, string blobId, CancellationToken cancellationToken);
}
