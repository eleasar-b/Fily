using System.Collections.Concurrent;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Previews;
using EByte.Fily.Contracts.Problems;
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
    // A request waits at most this long for a free slot, so thumbnails cannot take up all of a browser's connections.
    private static readonly TimeSpan _requestWait = TimeSpan.FromSeconds(5);

    // After every generator threw, a file is not tried again on this pod for this long.
    private static readonly TimeSpan _failureBackoff = TimeSpan.FromMinutes(10);

    // The most failures a pod remembers; beyond that, the oldest go first.
    private const int MaxFailures = 10_000;

    // Generating takes CPU and memory: at most two per pod at a time.
    private readonly SemaphoreSlim _semaphore = new(2);
    private readonly CancellationTokenSource _stopping = new();
    // Content blob and generators of files whose generators all threw, with when to try again. Only strings: unload-safe.
    private readonly ConcurrentDictionary<string, DateTimeOffset> _failures = new();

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
            await GetOrCreateAsync(file, Timeout.InfiniteTimeSpan, _stopping.Token);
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
    /// <exception cref="ProblemException">Too many thumbnails are being made on this pod to make this one now.</exception>
    public async Task<(Stream Content, string ContentType)?> OpenAsync(Node file, CancellationToken cancellationToken)
    {
        var blobThumbnail = await GetOrCreateAsync(file, _requestWait, cancellationToken);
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

    private async Task<BlobThumbnail?> GetOrCreateAsync(Node file, TimeSpan wait, CancellationToken cancellationToken)
    {
        if (file.Kind != NodeKind.File || file.BlobId is not { } blobId)
        {
            return null;
        }

        var existing = await _metadataStore.GetThumbnailAsync(blobId, cancellationToken);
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

        var failureKey = $"{blobId}/{generators}";
        if (HasFailedRecently(failureKey))
        {
            return null;
        }

        if (!await _semaphore.WaitAsync(wait, cancellationToken))
        {
            throw new ProblemException(FilesProblems.ThumbnailBusy);
        }

        try
        {
            // Another request may have made it while this one waited.
            existing = await _metadataStore.GetThumbnailAsync(blobId, cancellationToken);
            if (existing?.Generators == generators)
            {
                return existing;
            }

            if (HasFailedRecently(failureKey))
            {
                return null;
            }

            var (generatedThumbnail, answered) = await GenerateAsync(thumbnailGenerators, file, blobId, cancellationToken);
            if (!answered)
            {
                // Every generator threw, perhaps only because reading the blob failed: try again later.
                RememberFailure(failureKey);
                return null;
            }

            var thumbnailBlobId = generatedThumbnail is null ? null : await StoreAsync(generatedThumbnail.Content, cancellationToken);
            var blobThumbnail = new BlobThumbnail(blobId, thumbnailBlobId, generatedThumbnail?.ContentType, generators);
            if (await _metadataStore.SetThumbnailAsync(blobThumbnail, _timeProvider.GetUtcNow(), cancellationToken))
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

    private bool HasFailedRecently(string failureKey)
    {
        return _failures.TryGetValue(failureKey, out var retryAt) && retryAt > _timeProvider.GetUtcNow();
    }

    private void RememberFailure(string failureKey)
    {
        var now = _timeProvider.GetUtcNow();
        if (_failures.Count >= MaxFailures)
        {
            foreach (var failure in _failures.OrderBy(f => f.Value).Take((MaxFailures / 10) + 1).ToList())
            {
                _failures.TryRemove(failure.Key, out _);
            }
        }

        _failures[failureKey] = now + _failureBackoff;
    }

    /// <summary>Asks the generators in turn until one makes a usable thumbnail.</summary>
    /// <returns>The thumbnail, if any, and whether at least one generator answered without throwing.</returns>
    private async Task<(GeneratedThumbnail? Thumbnail, bool Answered)> GenerateAsync(List<IThumbnailGenerator> thumbnailGenerators, Node file, string blobId, CancellationToken cancellationToken)
    {
        // No generator left is an answer too: the old thumbnail is dropped.
        var answered = thumbnailGenerators.Count == 0;
        foreach (var thumbnailGenerator in thumbnailGenerators)
        {
            try
            {
                await using var content = await _blobStore.OpenReadAsync(blobId, cancellationToken);
                var generatedThumbnail = await thumbnailGenerator.GenerateAsync(content, file.Name, Size, cancellationToken);
                answered = true;
                if (generatedThumbnail is not null
                    && _contentTypes.Contains(generatedThumbnail.ContentType)
                    && generatedThumbnail.Content.Length is > 0 and <= MaxThumbnailBytes)
                {
                    return (generatedThumbnail, true);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ThumbnailLog.GeneratorFailed(_logger, ex, thumbnailGenerator.Name, blobId);
            }
        }

        return (null, answered);
    }

    private async Task<string> StoreAsync(byte[] content, CancellationToken cancellationToken)
    {
        var uploadId = await _blobStore.StartUploadAsync(cancellationToken);
        await _blobStore.AppendAsync(uploadId, new MemoryStream(content), content.Length, cancellationToken);
        return await _blobStore.CompleteUploadAsync(uploadId, cancellationToken);
    }
}
