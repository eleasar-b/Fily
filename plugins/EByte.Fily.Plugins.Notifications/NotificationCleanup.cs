using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Plugins.Notifications.Storage;
using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Notifications;

/// <summary>Once an hour, deletes notifications older than <see cref="Retention"/>. Every pod runs it; a lease lets one pod at a time do the work.</summary>
public sealed class NotificationCleanup : IAsyncDisposable
{
    /// <summary>How long a notification is kept.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    private static readonly TimeSpan _interval = TimeSpan.FromHours(1);

    private readonly NotificationStore _notificationStore;
    private readonly ILeaseProvider _leaseProvider;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<NotificationCleanup> _logger;
    private readonly CancellationTokenSource _stopping = new();
    private Task _runTask = Task.CompletedTask;

    /// <summary>Creates the cleanup.</summary>
    /// <param name="notificationStore">The stored notifications.</param>
    /// <param name="leaseProvider">The lease provider.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">Logs failed runs.</param>
    public NotificationCleanup(NotificationStore notificationStore, ILeaseProvider leaseProvider, TimeProvider timeProvider, ILogger<NotificationCleanup> logger)
    {
        _notificationStore = notificationStore;
        _leaseProvider = leaseProvider;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Starts cleaning up in the background until the plug-in is unloaded.</summary>
    public void Start()
    {
        // The loop runs as long as the plug-in: it must not carry the async locals of the request that loaded it.
        using (ExecutionContext.SuppressFlow())
        {
            _runTask = Task.Run(RunAsync, CancellationToken.None);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        await _runTask;
        _stopping.Dispose();
    }

    private async Task RunAsync()
    {
        using var periodicTimer = new PeriodicTimer(_interval, _timeProvider);
        try
        {
            do
            {
                await RunOnceAsync();
            }
            while (await periodicTimer.WaitForNextTickAsync(_stopping.Token));
        }
        catch (OperationCanceledException)
        {
            // The plug-in is unloading.
        }
    }

    private async Task RunOnceAsync()
    {
        try
        {
            await using var lease = await _leaseProvider.TryAcquireAsync("notifications:cleanup", _stopping.Token);
            if (lease is not null)
            {
                await _notificationStore.DeleteOldAsync(_timeProvider.GetUtcNow() - Retention, _stopping.Token);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            NotificationsLog.CleanupFailed(_logger, ex);
        }
    }
}
