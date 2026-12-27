using System.Globalization;
using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;

namespace EByte.Fily.Host.Storage;

/// <summary>
/// Once an hour, removes folders and files that have been in the trash for longer than
/// <see cref="StorageSettings.TrashRetentionDays"/>, then deletes the blobs no node has used for an hour.
/// Every pod runs it; a lease lets one pod at a time do the work.
/// </summary>
internal sealed class StorageCleanup : BackgroundService
{
    private const int BatchSize = 100;
    private static readonly TimeSpan _interval = TimeSpan.FromHours(1);

    // A copy that read its source just before the source was removed still finds the blob.
    private static readonly TimeSpan _orphanGracePeriod = TimeSpan.FromHours(1);

    private readonly ILeaseProvider _leaseProvider;
    private readonly IMetadataStore _metadataStore;
    private readonly IBlobStore _blobStore;
    private readonly IClientEvents _clientEvents;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<StorageCleanup> _logger;
    private readonly TimeSpan _trashRetention;

    /// <summary>Creates the cleanup.</summary>
    /// <param name="leaseProvider">The lease provider.</param>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="blobStore">The blob store.</param>
    /// <param name="clientEvents">Tells the owners of removed files that their storage changed.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="configuration">The application's configuration, for the trash retention.</param>
    /// <param name="logger">Logs runs.</param>
    public StorageCleanup(ILeaseProvider leaseProvider, IMetadataStore metadataStore, IBlobStore blobStore, IClientEvents clientEvents, TimeProvider timeProvider, IConfiguration configuration, ILogger<StorageCleanup> logger)
    {
        _leaseProvider = leaseProvider;
        _metadataStore = metadataStore;
        _blobStore = blobStore;
        _clientEvents = clientEvents;
        _timeProvider = timeProvider;
        _logger = logger;
        var value = configuration[StorageSettings.TrashRetentionDays];
        var days = string.IsNullOrWhiteSpace(value) ? StorageSettings.DefaultTrashRetentionDays
            : int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0 ? parsed
            : throw new InvalidOperationException($"{StorageSettings.TrashRetentionDays} must be a whole number of days above 0, not '{value}'.");
        _trashRetention = TimeSpan.FromDays(days);
    }

    /// <summary>Cleans up now, unless another pod is doing it.</summary>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>How many trashed nodes were removed and how many blobs were deleted.</returns>
    public async Task<(int NodeCount, int BlobCount)> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var lease = await _leaseProvider.TryAcquireAsync("storage:cleanup", cancellationToken);
        if (lease is null)
        {
            return (0, 0);
        }

        var now = _timeProvider.GetUtcNow();
        var nodeCount = 0;
        IReadOnlyList<Node> nodes;
        do
        {
            nodes = await _metadataStore.GetExpiredTrashAsync(now - _trashRetention, BatchSize, cancellationToken);
            foreach (var node in nodes)
            {
                await _metadataStore.RemoveNodeAsync(node.Id, now, cancellationToken);
                nodeCount++;
            }

            await _clientEvents.RaiseAsync([.. nodes.Select(n => n.OwnerId).Distinct()], IClientEvents.StorageChanged);
        }
        while (nodes.Count == BatchSize);

        var blobCount = 0;
        IReadOnlyList<string> blobIds;
        do
        {
            blobIds = await _metadataStore.GetOrphanedBlobsAsync(now - _orphanGracePeriod, BatchSize, cancellationToken);
            foreach (var blobId in blobIds)
            {
                // Blob first: if the pod dies in between, the next run finds the entry again.
                await _blobStore.DeleteAsync(blobId, cancellationToken);
                await _metadataStore.RemoveOrphanedBlobAsync(blobId, cancellationToken);
                blobCount++;
            }
        }
        while (blobIds.Count == BatchSize);

        return (nodeCount, blobCount);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var periodicTimer = new PeriodicTimer(_interval, _timeProvider);
        while (await periodicTimer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var (nodeCount, blobCount) = await RunOnceAsync(stoppingToken);
                if (nodeCount + blobCount > 0)
                {
                    StorageLog.CleanedUp(_logger, nodeCount, blobCount);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                StorageLog.CleanupFailed(_logger, ex);
            }
        }
    }
}
