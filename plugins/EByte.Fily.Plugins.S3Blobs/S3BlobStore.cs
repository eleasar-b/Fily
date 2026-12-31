using System.Buffers;
using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using EByte.Fily.Contracts.Storage;

namespace EByte.Fily.Plugins.S3Blobs;

/// <summary>
/// A blob store in an S3 bucket. An upload is an S3 multipart upload straight into the blob's key
/// <c>blobs/&lt;id&gt;</c>. S3 parts have a fixed size of at least 5 MiB, but a tus request can end
/// anywhere: the bytes after the last full part are kept in a tail object
/// <c>uploads/&lt;id&gt;/tail-&lt;n&gt;</c>, named after the part they will become. A tail counts only
/// while that part does not exist yet, so a pod that dies between writing a part and deleting the
/// tail leaves nothing that is counted twice.
/// </summary>
internal sealed class S3BlobStore : IBlobStore, IDisposable
{
    private const int BufferSize = 81920;

    private readonly AmazonS3Client _amazonS3Client;
    private readonly S3BlobsSettings _settings;

    /// <summary>Creates the store.</summary>
    /// <param name="amazonS3Client">The client; the store disposes it.</param>
    /// <param name="settings">The bucket, key prefix and part size.</param>
    public S3BlobStore(AmazonS3Client amazonS3Client, S3BlobsSettings settings)
    {
        _amazonS3Client = amazonS3Client;
        _settings = settings;
    }

    /// <inheritdoc />
    public async Task<string> StartUploadAsync(CancellationToken cancellationToken)
    {
        var blobId = Guid.NewGuid().ToString("N");
        var initiateMultipartUploadResponse = await _amazonS3Client.InitiateMultipartUploadAsync(
            new InitiateMultipartUploadRequest { BucketName = _settings.Bucket, Key = BlobKey(blobId) }, cancellationToken);
        return new S3Upload(blobId, initiateMultipartUploadResponse.UploadId).Id;
    }

    /// <inheritdoc />
    public async Task<long> GetUploadedLengthAsync(string uploadId, CancellationToken cancellationToken)
    {
        var s3Upload = S3Upload.Parse(uploadId);
        var parts = await ListPartsAsync(s3Upload, cancellationToken);
        if (parts is null)
        {
            // Completed (or never started): the blob tells its length.
            var metadataResponse = await GetMetadataAsync(BlobKey(s3Upload.BlobId), cancellationToken)
                ?? throw new FileNotFoundException($"There is no upload with id {uploadId}.");
            return metadataResponse.ContentLength;
        }

        var tailMetadata = await GetMetadataAsync(TailKey(s3Upload.BlobId, parts.Count + 1), cancellationToken);
        return parts.Sum(p => p.Size ?? 0) + (tailMetadata?.ContentLength ?? 0);
    }

    /// <inheritdoc />
    public async Task<long> AppendAsync(string uploadId, Stream content, long maxLength, CancellationToken cancellationToken)
    {
        var s3Upload = S3Upload.Parse(uploadId);
        var parts = await ListPartsAsync(s3Upload, cancellationToken) ?? throw new InvalidOperationException($"The upload {uploadId} is finished.");
        var partNumber = parts.Count + 1;
        using var partBuffer = new MemoryStream();
        await ReadTailAsync(s3Upload, partNumber, partBuffer, cancellationToken);
        var storedLength = partBuffer.Length;
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        long appended = 0;
        var failed = true;
        try
        {
            int read;
            while ((read = await content.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken)) > 0)
            {
                var allowed = (int)Math.Min(read, maxLength - appended);
                for (var written = 0; written < allowed;)
                {
                    var count = (int)Math.Max(0, Math.Min(allowed - written, _settings.PartSize - partBuffer.Length));
                    await partBuffer.WriteAsync(buffer.AsMemory(written, count), CancellationToken.None);
                    written += count;
                    if (partBuffer.Length >= _settings.PartSize)
                    {
                        await UploadPartAsync(s3Upload, partNumber, partBuffer, cancellationToken);
                        await DeleteKeyAsync(TailKey(s3Upload.BlobId, partNumber));
                        partNumber++;
                        partBuffer.SetLength(0);
                        storedLength = 0;
                    }
                }

                appended += allowed;
                if (allowed < read)
                {
                    throw new InvalidDataException("The upload is longer than its announced length.");
                }
            }

            failed = false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            // Keep what was read, also after a failure or a cancellation, so the client can resume from there.
            if (partBuffer.Length > storedLength)
            {
                try
                {
                    partBuffer.Position = 0;
                    await _amazonS3Client.PutObjectAsync(
                        new PutObjectRequest { BucketName = _settings.Bucket, Key = TailKey(s3Upload.BlobId, partNumber), InputStream = partBuffer, AutoCloseStream = false, UseChunkEncoding = false },
                        CancellationToken.None);
                }
                catch (Exception) when (failed)
                {
                    // S3 is likely why the request failed: report that first error, not this one.
                    // The client resumes from the bytes that did get stored.
                }
            }
        }

        return appended;
    }

    /// <inheritdoc />
    public async Task<string> CompleteUploadAsync(string uploadId, CancellationToken cancellationToken)
    {
        var s3Upload = S3Upload.Parse(uploadId);
        try
        {
            var parts = await ListPartsAsync(s3Upload, cancellationToken);
            if (parts is not null)
            {
                await CompleteMultipartUploadAsync(s3Upload, parts, cancellationToken);
            }
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode == "NoSuchUpload")
        {
            // Another pod completed it in the meantime; the blob below tells.
        }

        // Completed by this call, or before, for example by a pod that died right after.
        return await GetMetadataAsync(BlobKey(s3Upload.BlobId), cancellationToken) is not null
            ? s3Upload.BlobId
            : throw new FileNotFoundException($"There is no upload with id {uploadId}.");
    }

    /// <inheritdoc />
    public async Task AbortUploadAsync(string uploadId, CancellationToken cancellationToken)
    {
        var s3Upload = S3Upload.Parse(uploadId);
        await AbortMultipartUploadAsync(s3Upload, cancellationToken);
        await DeleteTailsAsync(s3Upload.BlobId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Stream> OpenReadAsync(string blobId, CancellationToken cancellationToken)
    {
        var blobKey = BlobKey(S3Upload.CheckBlobId(blobId));
        try
        {
            var getObjectResponse = await _amazonS3Client.GetObjectAsync(_settings.Bucket, blobKey, cancellationToken);
            // Disposing the stream ends the response and frees the connection.
            return getObjectResponse.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw new FileNotFoundException($"There is no blob with id {blobId}.", blobKey, ex);
        }
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string blobId, CancellationToken cancellationToken)
    {
        // S3 answers a delete of a missing key with success too.
        await _amazonS3Client.DeleteObjectAsync(_settings.Bucket, BlobKey(S3Upload.CheckBlobId(blobId)), cancellationToken);
        await DeleteTailsAsync(blobId, cancellationToken);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _amazonS3Client.Dispose();
    }

    private async Task CompleteMultipartUploadAsync(S3Upload s3Upload, List<PartDetail> parts, CancellationToken cancellationToken)
    {
        var partETags = parts.Select(p => new PartETag(p.PartNumber ?? 0, p.ETag)).ToList();
        using (var partBuffer = new MemoryStream())
        {
            await ReadTailAsync(s3Upload, parts.Count + 1, partBuffer, cancellationToken);
            if (partBuffer.Length > 0)
            {
                // The last part may be smaller than the others.
                var uploadPartResponse = await UploadPartAsync(s3Upload, parts.Count + 1, partBuffer, cancellationToken);
                partETags.Add(new PartETag(parts.Count + 1, uploadPartResponse.ETag));
            }
        }

        if (partETags.Count == 0)
        {
            // S3 cannot complete a multipart upload without parts: an empty blob is written directly.
            await _amazonS3Client.PutObjectAsync(new PutObjectRequest { BucketName = _settings.Bucket, Key = BlobKey(s3Upload.BlobId), ContentBody = string.Empty }, cancellationToken);
            await AbortMultipartUploadAsync(s3Upload, cancellationToken);
        }
        else
        {
            await _amazonS3Client.CompleteMultipartUploadAsync(
                new CompleteMultipartUploadRequest { BucketName = _settings.Bucket, Key = BlobKey(s3Upload.BlobId), UploadId = s3Upload.MultipartUploadId, PartETags = partETags },
                cancellationToken);
        }

        await DeleteTailsAsync(s3Upload.BlobId, cancellationToken);
    }

    private string BlobKey(string blobId)
    {
        return $"{_settings.KeyPrefix}blobs/{blobId}";
    }

    private string TailKey(string blobId, int partNumber)
    {
        return $"{TailPrefix(blobId)}tail-{partNumber}";
    }

    private string TailPrefix(string blobId)
    {
        return $"{_settings.KeyPrefix}uploads/{blobId}/";
    }

    /// <summary>Lists the parts of an upload in order, or returns <see langword="null"/> if S3 does not know the upload (any more).</summary>
    private async Task<List<PartDetail>?> ListPartsAsync(S3Upload s3Upload, CancellationToken cancellationToken)
    {
        var parts = new List<PartDetail>();
        var listPartsRequest = new ListPartsRequest { BucketName = _settings.Bucket, Key = BlobKey(s3Upload.BlobId), UploadId = s3Upload.MultipartUploadId };
        try
        {
            ListPartsResponse listPartsResponse;
            do
            {
                listPartsResponse = await _amazonS3Client.ListPartsAsync(listPartsRequest, cancellationToken);
                parts.AddRange(listPartsResponse.Parts ?? []);
                listPartsRequest.PartNumberMarker = listPartsResponse.NextPartNumberMarker?.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            while (listPartsResponse.IsTruncated == true);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode == "NoSuchUpload" || ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        parts.Sort((x, y) => (x.PartNumber ?? 0).CompareTo(y.PartNumber ?? 0));
        return parts;
    }

    private async Task<UploadPartResponse> UploadPartAsync(S3Upload s3Upload, int partNumber, MemoryStream partBuffer, CancellationToken cancellationToken)
    {
        // The SDK disposes the stream it sends: give it a view on the buffer, not the buffer itself.
        using var partStream = new MemoryStream(partBuffer.GetBuffer(), 0, (int)partBuffer.Length, writable: false);
        return await _amazonS3Client.UploadPartAsync(
            new UploadPartRequest
            {
                BucketName = _settings.Bucket,
                Key = BlobKey(s3Upload.BlobId),
                UploadId = s3Upload.MultipartUploadId,
                PartNumber = partNumber,
                InputStream = partStream,
                PartSize = partStream.Length,
                UseChunkEncoding = false,
            },
            cancellationToken);
    }

    private async Task ReadTailAsync(S3Upload s3Upload, int partNumber, MemoryStream partBuffer, CancellationToken cancellationToken)
    {
        try
        {
            using var getObjectResponse = await _amazonS3Client.GetObjectAsync(_settings.Bucket, TailKey(s3Upload.BlobId, partNumber), cancellationToken);
            await getObjectResponse.ResponseStream.CopyToAsync(partBuffer, cancellationToken);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // No bytes after the last full part yet.
        }
    }

    private async Task<GetObjectMetadataResponse?> GetMetadataAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            return await _amazonS3Client.GetObjectMetadataAsync(_settings.Bucket, key, cancellationToken);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private async Task AbortMultipartUploadAsync(S3Upload s3Upload, CancellationToken cancellationToken)
    {
        try
        {
            await _amazonS3Client.AbortMultipartUploadAsync(_settings.Bucket, BlobKey(s3Upload.BlobId), s3Upload.MultipartUploadId, cancellationToken);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode == "NoSuchUpload" || ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Aborted or completed before.
        }
    }

    private async Task DeleteTailsAsync(string blobId, CancellationToken cancellationToken)
    {
        var listObjectsV2Response = await _amazonS3Client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = _settings.Bucket, Prefix = TailPrefix(blobId) }, cancellationToken);
        foreach (var s3Object in listObjectsV2Response.S3Objects ?? [])
        {
            await DeleteKeyAsync(s3Object.Key);
        }
    }

    private async Task DeleteKeyAsync(string key)
    {
        // Not cancelled: a tail left behind after its part was written only wastes space.
        await _amazonS3Client.DeleteObjectAsync(_settings.Bucket, key, CancellationToken.None);
    }
}
