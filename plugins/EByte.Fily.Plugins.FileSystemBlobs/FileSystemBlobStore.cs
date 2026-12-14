using EByte.Fily.Contracts.Storage;

namespace EByte.Fily.Plugins.FileSystemBlobs;

/// <summary>
/// A blob store on a file system: unfinished uploads in <c>uploads/</c>, finished blobs in
/// <c>blobs/</c>, each a file named by its id.
/// </summary>
internal sealed class FileSystemBlobStore : IBlobStore
{
    private const int BufferSize = 81920;

    private readonly string _uploadDirectory;
    private readonly string _blobDirectory;

    /// <summary>Creates the store and its folders.</summary>
    /// <param name="rootPath">The full path of the folder that holds everything.</param>
    public FileSystemBlobStore(string rootPath)
    {
        _uploadDirectory = Directory.CreateDirectory(Path.Combine(rootPath, "uploads")).FullName;
        _blobDirectory = Directory.CreateDirectory(Path.Combine(rootPath, "blobs")).FullName;
    }

    /// <inheritdoc />
    public async Task<string> StartUploadAsync(CancellationToken cancellationToken)
    {
        var uploadId = Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(UploadPath(uploadId), [], cancellationToken);
        return uploadId;
    }

    /// <inheritdoc />
    public Task<long> GetUploadedLengthAsync(string uploadId, CancellationToken cancellationToken)
    {
        var uploadPath = UploadPath(uploadId);
        return Task.FromResult(new FileInfo(File.Exists(uploadPath) ? uploadPath : BlobPath(uploadId)).Length);
    }

    /// <inheritdoc />
    public async Task<long> AppendAsync(string uploadId, Stream content, long maxLength, CancellationToken cancellationToken)
    {
        // Disposing flushes what was read, also after a failure, so the client can resume from there.
        await using var fileStream = new FileStream(UploadPath(uploadId), FileMode.Append, FileAccess.Write, FileShare.Read, BufferSize, useAsync: true);
        var buffer = new byte[BufferSize];
        long appended = 0;
        int read;
        while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
        {
            var allowed = (int)Math.Min(read, maxLength - appended);
            await fileStream.WriteAsync(buffer.AsMemory(0, allowed), CancellationToken.None);
            appended += allowed;
            if (allowed < read)
            {
                throw new InvalidDataException("The upload is longer than its announced length.");
            }
        }

        return appended;
    }

    /// <inheritdoc />
    public Task<string> CompleteUploadAsync(string uploadId, CancellationToken cancellationToken)
    {
        // The blob keeps the upload's id, so a second call finds the blob already in place.
        var uploadPath = UploadPath(uploadId);
        if (File.Exists(uploadPath))
        {
            File.Move(uploadPath, BlobPath(uploadId), overwrite: true);
        }

        return Task.FromResult(uploadId);
    }

    /// <inheritdoc />
    public Task AbortUploadAsync(string uploadId, CancellationToken cancellationToken)
    {
        File.Delete(UploadPath(uploadId));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<Stream> OpenReadAsync(string blobId, CancellationToken cancellationToken)
    {
        var blobPath = BlobPath(blobId);
        if (!File.Exists(blobPath))
        {
            throw new FileNotFoundException($"There is no blob with id {blobId}.", blobPath);
        }

        return Task.FromResult<Stream>(new FileStream(blobPath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true));
    }

    /// <inheritdoc />
    public Task DeleteAsync(string blobId, CancellationToken cancellationToken)
    {
        File.Delete(BlobPath(blobId));
        return Task.CompletedTask;
    }

    private string UploadPath(string uploadId)
    {
        return Path.Combine(_uploadDirectory, CheckId(uploadId));
    }

    private string BlobPath(string blobId)
    {
        return Path.Combine(_blobDirectory, CheckId(blobId));
    }

    private static string CheckId(string id)
    {
        // Ids become file names: only accept the ones this store hands out.
        return Guid.TryParseExact(id, "N", out _) ? id : throw new ArgumentException($"'{id}' is not an id of this store.", nameof(id));
    }
}
