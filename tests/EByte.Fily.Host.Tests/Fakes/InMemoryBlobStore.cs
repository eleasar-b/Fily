using System.Collections.Concurrent;
using EByte.Fily.Contracts.Storage;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A blob store in memory, for tests. It keeps the bytes read before a failure, as the contract asks.</summary>
internal sealed class InMemoryBlobStore : IBlobStore
{
    private readonly ConcurrentDictionary<string, MemoryStream> _uploads = new();
    private readonly ConcurrentDictionary<string, byte[]> _blobs = new();
    private readonly ConcurrentDictionary<string, long> _zeroBlobs = new();

    private Action? _afterFirstPart;

    /// <summary>Sets an action that runs once, after the first part of a write is stored.</summary>
    public Action? AfterFirstPart
    {
        set => _afterFirstPart = value;
    }

    public Task<string> StartUploadAsync(CancellationToken cancellationToken)
    {
        var uploadId = Guid.NewGuid().ToString("N");
        _uploads[uploadId] = new MemoryStream();
        return Task.FromResult(uploadId);
    }

    public Task<long> GetUploadedLengthAsync(string uploadId, CancellationToken cancellationToken)
    {
        return Task.FromResult(_uploads.TryGetValue(uploadId, out var memoryStream) ? memoryStream.Length : _blobs[uploadId].LongLength);
    }

    public async Task<long> AppendAsync(string uploadId, Stream content, long maxLength, CancellationToken cancellationToken)
    {
        var memoryStream = _uploads[uploadId];
        var buffer = new byte[8192];
        long appended = 0;
        int read;
        while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
        {
            var allowed = (int)Math.Min(read, maxLength - appended);
            memoryStream.Write(buffer, 0, allowed);
            appended += allowed;
            Interlocked.Exchange(ref _afterFirstPart, null)?.Invoke();
            if (allowed < read)
            {
                throw new InvalidDataException("The upload is longer than announced.");
            }
        }

        return appended;
    }

    public Task<string> CompleteUploadAsync(string uploadId, CancellationToken cancellationToken)
    {
        if (_uploads.TryRemove(uploadId, out var memoryStream))
        {
            _blobs[uploadId] = memoryStream.ToArray();
        }

        return Task.FromResult(uploadId);
    }

    public Task AbortUploadAsync(string uploadId, CancellationToken cancellationToken)
    {
        _uploads.TryRemove(uploadId, out _);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string blobId, CancellationToken cancellationToken)
    {
        _blobs.TryRemove(blobId, out _);
        return Task.CompletedTask;
    }

    /// <summary>Gets the number of finished blobs.</summary>
    public int BlobCount => _blobs.Count;

    /// <summary>Returns whether a blob exists.</summary>
    /// <param name="blobId">The blob's id.</param>
    /// <returns><see langword="true"/> if it exists.</returns>
    public bool Contains(string blobId)
    {
        return _blobs.ContainsKey(blobId);
    }

    /// <summary>Adds a blob of zeros that takes no memory, however long it is.</summary>
    /// <param name="length">The blob's length.</param>
    /// <returns>The blob's id.</returns>
    public string AddZeros(long length)
    {
        var blobId = Guid.NewGuid().ToString("N");
        _zeroBlobs[blobId] = length;
        return blobId;
    }

    public Task<Stream> OpenReadAsync(string blobId, CancellationToken cancellationToken)
    {
        if (_zeroBlobs.TryGetValue(blobId, out var length))
        {
            return Task.FromResult<Stream>(new ZeroStream(length));
        }

        return _blobs.TryGetValue(blobId, out var bytes)
            ? Task.FromResult<Stream>(new MemoryStream(bytes, writable: false))
            : throw new FileNotFoundException(blobId);
    }
}
