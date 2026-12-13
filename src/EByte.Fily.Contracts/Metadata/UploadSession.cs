namespace EByte.Fily.Contracts.Metadata;

/// <summary>An upload that has started and not finished yet.</summary>
/// <param name="Id">The upload's id; it is part of the upload URL.</param>
/// <param name="ParentId">The folder the file goes into when the upload completes.</param>
/// <param name="FileName">The name the file gets.</param>
/// <param name="Length">The file's total length in bytes.</param>
/// <param name="BlobUploadId">The id of the unfinished upload in the blob store.</param>
/// <param name="Metadata">The upload's metadata as the client sent it (the tus <c>Upload-Metadata</c> header).</param>
/// <param name="Created">When the upload started.</param>
public sealed record UploadSession(
    Guid Id,
    Guid ParentId,
    string FileName,
    long Length,
    string BlobUploadId,
    string Metadata,
    DateTimeOffset Created);
