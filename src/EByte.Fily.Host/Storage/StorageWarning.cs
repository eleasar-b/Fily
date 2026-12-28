using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Notifications;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Host.Users;

namespace EByte.Fily.Host.Storage;

/// <summary>
/// Notifies people when their storage reaches 90 % of their quota, and again when it is full. The level is
/// remembered with the account, so they hear once each time it rises, whichever pod notices.
/// </summary>
internal sealed class StorageWarning
{
    private readonly IUserStore _userStore;
    private readonly IMetadataStore _metadataStore;
    private readonly IQuotaPolicy _quotaPolicy;
    private readonly INotifier _notifier;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<StorageWarning> _logger;

    /// <summary>Creates the warning.</summary>
    /// <param name="userStore">The accounts, which remember the level.</param>
    /// <param name="metadataStore">The metadata store, for the storage in use.</param>
    /// <param name="quotaPolicy">Decides each account's quota.</param>
    /// <param name="notifier">Notifies the people.</param>
    /// <param name="timeProvider">The clock, for which unfinished uploads still count.</param>
    /// <param name="logger">Logs what fails.</param>
    public StorageWarning(IUserStore userStore, IMetadataStore metadataStore, IQuotaPolicy quotaPolicy, INotifier notifier, TimeProvider timeProvider, ILogger<StorageWarning> logger)
    {
        _userStore = userStore;
        _metadataStore = metadataStore;
        _quotaPolicy = quotaPolicy;
        _notifier = notifier;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Checks accounts whose storage or quota changed. A failure is logged and not thrown, and there is no
    /// cancellation: the change has already happened.
    /// </summary>
    /// <param name="userIds">The accounts' ids.</param>
    /// <returns>A task that completes when the people who need to know are notified.</returns>
    public async Task CheckAsync(IReadOnlyCollection<Guid> userIds)
    {
        if (userIds.Count == 0)
        {
            return;
        }

        try
        {
            // shortcut: sums up an account's storage after every upload, as the quota check does before it; keep a running total when that gets slow.
            // Disabled accounts get no notification, so their level stays until they are enabled and could hear about it.
            var limits = (await _userStore.GetUsersAsync(userIds, CancellationToken.None)).Where(u => !u.IsDisabled).ToDictionary(u => u.Id, _quotaPolicy.GetQuotaBytes);
            // Without a limit the level is always none, whatever is in use.
            var limitedIds = limits.Where(l => l.Value is not null).Select(l => l.Key).ToList();
            var storageUsage = await _metadataStore.GetStorageUsageAsync(limitedIds, _timeProvider.GetUtcNow(), CancellationToken.None);
            foreach (var (userId, quotaBytes) in limits)
            {
                var usedBytes = storageUsage.GetValueOrDefault(userId)?.TotalBytes ?? 0;
                var storageWarningLevel = GetLevel(usedBytes, quotaBytes);
                if (await _userStore.SetStorageWarningAsync(userId, storageWarningLevel, CancellationToken.None))
                {
                    await _notifier.NotifyAsync(PrincipalKind.User, userId.ToString(), null, CreateNotification(storageWarningLevel, usedBytes, quotaBytes));
                }
            }
        }
        catch (Exception ex)
        {
            StorageLog.WarningFailed(_logger, ex);
        }
    }

    private static StorageWarningLevel GetLevel(long usedBytes, long? quotaBytes)
    {
        if (quotaBytes is not { } limit || usedBytes < limit * AdminUsers.NearQuotaShare || usedBytes == 0)
        {
            return StorageWarningLevel.None;
        }

        return usedBytes < limit ? StorageWarningLevel.AlmostFull : StorageWarningLevel.Full;
    }

    private static Notification CreateNotification(StorageWarningLevel storageWarningLevel, long usedBytes, long? quotaBytes)
    {
        // One key for both levels: "full" takes the place of "almost full".
        const string Key = "fily.storage";
        const string Link = "/account";
        if (storageWarningLevel == StorageWarningLevel.Full)
        {
            return new Notification("fily.storage-full", "Your storage is full", Link, Key);
        }

        var percent = (long)(100.0 * usedBytes / quotaBytes!.Value);
        return new Notification("fily.storage-almost-full", $"Your storage is {percent}% full", Link, Key)
        {
            Parameters = [new ProblemParameter("percent", percent)],
        };
    }
}
