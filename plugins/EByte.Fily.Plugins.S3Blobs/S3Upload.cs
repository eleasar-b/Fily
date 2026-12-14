namespace EByte.Fily.Plugins.S3Blobs;

/// <summary>
/// An unfinished upload: the blob it becomes and the S3 multipart upload that writes it. Its id
/// carries both, so the store keeps no state of its own.
/// </summary>
/// <param name="BlobId">The id of the blob the upload becomes.</param>
/// <param name="MultipartUploadId">The S3 multipart upload's id.</param>
internal readonly record struct S3Upload(string BlobId, string MultipartUploadId)
{
    private const int BlobIdLength = 32;

    /// <summary>Gets the upload's id, as the store hands it out.</summary>
    public string Id => $"{BlobId}.{MultipartUploadId}";

    /// <summary>Reads an upload id that the store handed out.</summary>
    /// <param name="uploadId">The upload's id.</param>
    /// <returns>The upload.</returns>
    /// <exception cref="ArgumentException">The id was not handed out by this store.</exception>
    public static S3Upload Parse(string uploadId)
    {
        // The blob id has a fixed length, so the S3 id after it may hold any character.
        if (uploadId.Length > BlobIdLength + 1 && uploadId[BlobIdLength] == '.')
        {
            return new S3Upload(CheckBlobId(uploadId[..BlobIdLength]), uploadId[(BlobIdLength + 1)..]);
        }

        throw new ArgumentException($"'{uploadId}' is not an upload id of this store.", nameof(uploadId));
    }

    /// <summary>Checks that a blob id is one the store hands out, so it is safe in an object key.</summary>
    /// <param name="blobId">The blob's id.</param>
    /// <returns><paramref name="blobId"/>.</returns>
    /// <exception cref="ArgumentException">The id was not handed out by this store.</exception>
    public static string CheckBlobId(string blobId)
    {
        return Guid.TryParseExact(blobId, "N", out _) ? blobId : throw new ArgumentException($"'{blobId}' is not a blob id of this store.", nameof(blobId));
    }
}
