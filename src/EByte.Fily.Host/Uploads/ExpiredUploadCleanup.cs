using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Contracts.Uploads;

namespace EByte.Fily.Host.Uploads;

/// <summary>
/// Once an hour, discards unfinished uploads that can no longer be continued (idle for
/// <see cref="UploadSession.Lifetime"/>) together with their bytes in the blob store. Every pod runs
/// it; a lease lets one pod at a time do the work.
/// </summary>
internal sealed class ExpiredUploadCleanup : BackgroundService
{
    private const int BatchSize = 100;
    private static readonly TimeSpan _interval = TimeSpan.FromHours(1);

    private readonly ILeaseProvider _leaseProvider;
    private readonly IMetadataStore _metadataStore;
    private readonly IBlobStore _blobStore;
    private readonly IClientEvents _clientEvents;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ExpiredUploadCleanup> _logger;

    /// <summary>Creates the cleanup.</summary>
    /// <param name="leaseProvider">The lease provider.</param>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="blobStore">The blob store.</param>
    /// <param name="clientEvents">Tells people that their storage changed.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">Logs failed runs.</param>
    public ExpiredUploadCleanup(ILeaseProvider leaseProvider, IMetadataStore metadataStore, IBlobStore blobStore, IClientEvents clientEvents, TimeProvider timeProvider, ILogger<ExpiredUploadCleanup> logger)
    {
        _leaseProvider = leaseProvider;
        _metadataStore = metadataStore;
        _blobStore = blobStore;
        _clientEvents = clientEvents;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Discards the expired uploads now, unless another pod is doing it.</summary>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>How many uploads were discarded.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var lease = await _leaseProvider.TryAcquireAsync("uploads:cleanup", cancellationToken);
        if (lease is null)
        {
            return 0;
        }

        var idleSince = _timeProvider.GetUtcNow() - UploadSession.Lifetime;
        var count = 0;
        IReadOnlyList<UploadSession> uploadSessions;
        do
        {
            uploadSessions = await _metadataStore.GetIdleUploadSessionsAsync(idleSince, BatchSize, cancellationToken);
            foreach (var uploadSession in uploadSessions)
            {
                // Bytes first: if the pod dies in between, the next run finds the session again.
                await _blobStore.AbortUploadAsync(uploadSession.BlobUploadId, cancellationToken);
                await _metadataStore.RemoveUploadSessionAsync(uploadSession.Id, cancellationToken);
                count++;
            }

            await _clientEvents.RaiseAsync([.. uploadSessions.Select(u => u.OwnerId).Distinct()], IClientEvents.StorageChanged);
        }
        while (uploadSessions.Count == BatchSize);

        return count;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var periodicTimer = new PeriodicTimer(_interval, _timeProvider);
        while (await periodicTimer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var count = await RunOnceAsync(stoppingToken);
                if (count > 0)
                {
                    UploadLog.UploadsDiscarded(_logger, count);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                UploadLog.CleanupFailed(_logger, ex);
            }
        }
    }
}
