using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Previews;
using EByte.Fily.Contracts.Storage;
using EByte.Splicer;
using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Files.Previews;

/// <summary>
/// Gets thumbnails from the <see cref="IThumbnailGenerator"/>s that plug-ins register and keeps them as
/// blobs: right after an upload, in the background, and on request when one is missing or the generators
/// changed since it was made. A thumbnail belongs to a blob, so copies share it.
/// </summary>
public sealed class ThumbnailService : IDisposable
{
    /// <summary>The longest side of a thumbnail, in pixels.</summary>
    public const int Size = 256;

    /// <summary>Generated thumbnails above this size are discarded.</summary>
    public const int MaxThumbnailBytes = 1024 * 1024;

    // Only images a browser shows without running scripts: a generator from any plug-in must not be able to serve HTML.
    private static readonly HashSet<string> _contentTypes = ["image/webp", "image/png", "image/jpeg"];

    private readonly IMetadataStore _metadataStore;
    private readonly IBlobStore _blobStore;
    private readonly IExtensions<IThumbnailGenerator> _thumbnailGenerators;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ThumbnailService> _logger;
    // Generating takes CPU and memory: at most two per pod at a time.
    private readonly SemaphoreSlim _semaphore = new(2);
    private readonly CancellationTokenSource _stopping = new();

    /// <summary>Initializes a new instance of the <see cref="ThumbnailService"/> class.</summary>
    /// <param name="metadataStore">The metadata store, which records the thumbnails.</param>
    /// <param name="blobStore">The blob store, which holds files and thumbnails.</param>
    /// <param name="thumbnailGenerators">The generators that plug-ins register.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">The logger.</param>
    public ThumbnailService(IMetadataStore metadataStore, IBlobStore blobStore, IExtensions<IThumbnailGenerator> thumbnailGenerators, TimeProvider timeProvider, ILogger<ThumbnailService> logger)
    {
        _metadataStore = metadataStore;
        _blobStore = blobStore;
        _thumbnailGenerators = thumbnailGenerators;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Returns a check, for one listing, whether a file can have a thumbnail by its name and size.</summary>
    /// <returns>The check, with the generators loaded now.</returns>
    public ThumbnailCheck CreateCheck()
    {
        return new ThumbnailCheck(_thumbnailGenerators.GetAll());
    }

    /// <summary>Starts making a file's thumbnail in the background, if a generator can make one.</summary>
    /// <param name="file">The file.</param>
    public void Start(Node file)
    {
        if (CreateCheck().HasThumbnail(file))
        {
            _ = Task.Run(() => MakeInBackgroundAsync(file), _stopping.Token);
        }
    }

    private async Task MakeInBackgroundAsync(Node file)
    {
        try
        {
            await GetOrCreateAsync(file, _stopping.Token);
        }
        catch (Exception ex) when (!_stopping.IsCancellationRequested)
        {
            ThumbnailLog.ThumbnailFailed(_logger, ex, file.BlobId);
        }
    }

    /// <summary>Opens a file's thumbnail, making it first if it is missing or the generators changed.</summary>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The thumbnail and its content type, or null if the file has none; the caller disposes the stream.</returns>
    public async Task<(Stream Content, string ContentType)?> OpenAsync(Node file, CancellationToken cancellationToken)
    {
        var blobThumbnail = await GetOrCreateAsync(file, cancellationToken);
        return blobThumbnail is { ThumbnailBlobId: { } thumbnailBlobId, ContentType: { } contentType }
            ? (await _blobStore.OpenReadAsync(thumbnailBlobId, cancellationToken), contentType)
            : null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _stopping.Cancel();
        _stopping.Dispose();
    }

    private async Task<BlobThumbnail?> GetOrCreateAsync(Node file, CancellationToken cancellationToken)
    {
        if (file.Kind != NodeKind.File || file.BlobId is not { } blobId)
        {
            return null;
        }

        var metadata = _metadataStore;
        var existing = await metadata.GetThumbnailAsync(blobId, cancellationToken);
        var thumbnailGenerators = _thumbnailGenerators.GetAll()
            .Select(g => (ThumbnailGenerator: g, Priority: g.GetPriority(file.Name, file.Size)))
            .Where(p => p.Priority is not null)
            .OrderByDescending(p => p.Priority)
            .ThenBy(p => p.ThumbnailGenerator.Name, StringComparer.Ordinal)
            .Select(p => p.ThumbnailGenerator)
            .ToList();
        var generators = string.Join(",", thumbnailGenerators.Select(g => g.Name));
        if (existing?.Generators == generators || (existing is null && thumbnailGenerators.Count == 0))
        {
            return existing;
        }

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            // Another request may have made it while this one waited.
            existing = await metadata.GetThumbnailAsync(blobId, cancellationToken);
            if (existing?.Generators == generators)
            {
                return existing;
            }

            var generatedThumbnail = await GenerateAsync(thumbnailGenerators, file, blobId, cancellationToken);
            var thumbnailBlobId = generatedThumbnail is null ? null : await StoreAsync(generatedThumbnail.Content, cancellationToken);
            var blobThumbnail = new BlobThumbnail(blobId, thumbnailBlobId, generatedThumbnail?.ContentType, generators);
            if (await metadata.SetThumbnailAsync(blobThumbnail, _timeProvider.GetUtcNow(), cancellationToken))
            {
                return blobThumbnail;
            }

            // No file uses the blob any more.
            if (thumbnailBlobId is not null)
            {
                await _blobStore.DeleteAsync(thumbnailBlobId, cancellationToken);
            }

            return null;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>Asks the generators in turn until one makes a usable thumbnail.</summary>
    private async Task<GeneratedThumbnail?> GenerateAsync(List<IThumbnailGenerator> thumbnailGenerators, Node file, string blobId, CancellationToken cancellationToken)
    {
        foreach (var thumbnailGenerator in thumbnailGenerators)
        {
            try
            {
                await using var content = await _blobStore.OpenReadAsync(blobId, cancellationToken);
                var generatedThumbnail = await thumbnailGenerator.GenerateAsync(content, file.Name, Size, cancellationToken);
                if (generatedThumbnail is not null
                    && _contentTypes.Contains(generatedThumbnail.ContentType)
                    && generatedThumbnail.Content.Length is > 0 and <= MaxThumbnailBytes)
                {
                    return generatedThumbnail;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ThumbnailLog.GeneratorFailed(_logger, ex, thumbnailGenerator.Name, blobId);
            }
        }

        return null;
    }

    private async Task<string> StoreAsync(byte[] content, CancellationToken cancellationToken)
    {
        var blobs = _blobStore;
        var uploadId = await blobs.StartUploadAsync(cancellationToken);
        await blobs.AppendAsync(uploadId, new MemoryStream(content), content.Length, cancellationToken);
        return await blobs.CompleteUploadAsync(uploadId, cancellationToken);
    }
}
