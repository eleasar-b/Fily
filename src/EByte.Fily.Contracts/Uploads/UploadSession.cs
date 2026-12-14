namespace EByte.Fily.Contracts.Uploads;

/// <summary>An upload that has started and not finished yet.</summary>
/// <param name="Id">The upload's id; it is part of the upload URL.</param>
/// <param name="Length">The upload's total length in bytes.</param>
/// <param name="BlobUploadId">The id of the unfinished upload in the blob store.</param>
/// <param name="Metadata">The upload's metadata as the client sent it (the tus <c>Upload-Metadata</c> header).</param>
/// <param name="OwnerId">The account whose quota the upload counts against: the owner of the target folder.</param>
/// <param name="CreatedBy">The account that started the upload; only it may continue or cancel it.</param>
/// <param name="Created">When the upload started.</param>
/// <param name="LastActivity">When bytes were last sent to the upload, or when it started.</param>
public sealed record UploadSession(
    Guid Id,
    long Length,
    string BlobUploadId,
    string Metadata,
    Guid OwnerId,
    Guid CreatedBy,
    DateTimeOffset Created,
    DateTimeOffset LastActivity)
{
    /// <summary>
    /// How long after <see cref="LastActivity"/> an upload can be continued and counts against the
    /// quota. Both end together, so an upload that no longer counts can never complete, and an
    /// upload that keeps going never ends.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);
}
