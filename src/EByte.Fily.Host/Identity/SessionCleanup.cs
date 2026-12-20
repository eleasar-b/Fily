using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Users;

namespace EByte.Fily.Host.Identity;

/// <summary>
/// Once an hour, removes the recorded sessions whose cookies have expired (unused for
/// <see cref="IdleTimeout"/>). Every pod runs it; a lease lets one pod at a time do the work.
/// </summary>
internal sealed class SessionCleanup : BackgroundService
{
    /// <summary>How long a session may go unused before its cookie expires.</summary>
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(8);

    private static readonly TimeSpan _interval = TimeSpan.FromHours(1);

    private readonly FilyStores _filyStores;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SessionCleanup> _logger;

    /// <summary>Creates the cleanup.</summary>
    /// <param name="filyStores">The stores.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="logger">Logs failed runs.</param>
    public SessionCleanup(FilyStores filyStores, TimeProvider timeProvider, ILogger<SessionCleanup> logger)
    {
        _filyStores = filyStores;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Removes the expired sessions now, unless another pod is doing it.</summary>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>How many sessions were removed.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var lease = await _filyStores.Leases.TryAcquireAsync("sessions:cleanup", cancellationToken);
        if (lease is null)
        {
            return 0;
        }

        // A record's last-active time lags its cookie by up to the precision, so a session still in use keeps its record.
        return await _filyStores.Users.RemoveIdleSessionsAsync(_timeProvider.GetUtcNow() - IdleTimeout - UserAccountMiddleware.LastActivePrecision, cancellationToken);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var periodicTimer = new PeriodicTimer(_interval, _timeProvider);
        while (await periodicTimer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                SessionLog.CleanupFailed(_logger, ex);
            }
        }
    }
}
