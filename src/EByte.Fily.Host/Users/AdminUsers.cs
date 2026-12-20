using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using Microsoft.Extensions.Options;

namespace EByte.Fily.Host.Users;

/// <summary>Reads accounts, their storage and their groups for the administration page.</summary>
/// <remarks>
/// shortcut: reads every account and its usage per request and filters in the host (two queries);
/// move filtering, paging and the group list into the user store at about 10,000 accounts. The API stays.
/// </remarks>
internal sealed class AdminUsers
{
    /// <summary>The share of its quota from which an account counts as near its quota.</summary>
    public const double NearQuotaShare = 0.9;

    private const int FirstMemberCount = 4;

    private readonly IUserStore _userStore;
    private readonly IMetadataStore _metadataStore;
    private readonly QuotaPolicy _quotaPolicy;
    private readonly TimeProvider _timeProvider;
    private readonly IOptionsMonitor<UserSettings> _userSettings;

    /// <summary>Creates the reader.</summary>
    /// <param name="userStore">The user store.</param>
    /// <param name="metadataStore">The metadata store, for storage usage.</param>
    /// <param name="quotaPolicy">Decides each account's quota.</param>
    /// <param name="timeProvider">The clock, for which unfinished uploads still count.</param>
    /// <param name="userSettings">The settings of accounts, for the admin group.</param>
    public AdminUsers(IUserStore userStore, IMetadataStore metadataStore, QuotaPolicy quotaPolicy, TimeProvider timeProvider, IOptionsMonitor<UserSettings> userSettings)
    {
        _userStore = userStore;
        _metadataStore = metadataStore;
        _quotaPolicy = quotaPolicy;
        _timeProvider = timeProvider;
        _userSettings = userSettings;
    }

    /// <summary>Returns every account, by name.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The accounts.</returns>
    public async Task<IReadOnlyList<AdminUser>> GetAllAsync(CancellationToken cancellationToken)
    {
        var userAccounts = await _userStore.GetAllUsersAsync(cancellationToken);
        var storageUsage = await _metadataStore.GetStorageUsageAsync(null, _timeProvider.GetUtcNow(), cancellationToken);
        return [.. userAccounts.Select(u => ToAdminUser(u, storageUsage.GetValueOrDefault(u.Id)))];
    }

    /// <summary>Returns one account.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The account, or <see langword="null"/> if there is none with that id.</returns>
    public async Task<AdminUser?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var userAccount = await _userStore.GetUserAsync(userId, cancellationToken);
        return userAccount is null ? null : await ToAdminUserAsync(userAccount, cancellationToken);
    }

    /// <summary>Returns an account as the administration page shows it, with its current storage.</summary>
    /// <param name="userAccount">The account.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The account.</returns>
    public async Task<AdminUser> ToAdminUserAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        var storageUsage = await _metadataStore.GetStorageUsageAsync([userAccount.Id], _timeProvider.GetUtcNow(), cancellationToken);
        return ToAdminUser(userAccount, storageUsage.GetValueOrDefault(userAccount.Id));
    }

    /// <summary>Returns the figures at the top of the administration page.</summary>
    /// <param name="adminUsers">Every account.</param>
    /// <returns>The figures.</returns>
    public AdminUserSummary Summarize(IReadOnlyList<AdminUser> adminUsers)
    {
        return new AdminUserSummary(
            adminUsers.Count,
            adminUsers.Count(u => u.IsAdmin),
            adminUsers.Count(u => u.IsDisabled),
            adminUsers.Count(u => u.IsNearQuota),
            adminUsers.SelectMany(u => u.Groups).Distinct(StringComparer.Ordinal).Count(),
            adminUsers.Sum(u => u.Storage.TotalBytes),
            _quotaPolicy.DefaultQuotaBytes,
            adminUsers.Count(u => u.Quota == QuotaKind.Default));
    }

    /// <summary>Returns the groups that any account belongs to, by name.</summary>
    /// <param name="adminUsers">Every account.</param>
    /// <returns>The groups.</returns>
    public IReadOnlyList<AdminGroup> GetGroups(IReadOnlyList<AdminUser> adminUsers)
    {
        var adminGroup = _userSettings.CurrentValue.AdminGroup;
        return adminUsers.SelectMany(u => u.Groups.Select(g => (Group: g, User: u)))
            .GroupBy(m => m.Group, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AdminGroup(
                g.Key,
                g.Key == adminGroup,
                g.Count(),
                [.. g.Take(FirstMemberCount).Select(m => new AdminGroupMember(m.User.Id, m.User.Name))],
                g.Sum(m => m.User.Storage.TotalBytes)))
            .ToList();
    }

    private AdminUser ToAdminUser(UserAccount userAccount, StorageUsage? storageUsage)
    {
        storageUsage ??= new StorageUsage(0, 0, 0);
        var quotaBytes = _quotaPolicy.GetQuotaBytes(userAccount);
        var quotaKind = userAccount.QuotaBytes switch
        {
            null => QuotaKind.Default,
            UserAccount.NoQuotaLimit => QuotaKind.NoLimit,
            _ => QuotaKind.Custom,
        };
        return new AdminUser(
            userAccount.Id,
            userAccount.Name,
            userAccount.Email,
            userAccount.Groups,
            userAccount.IsAdmin,
            userAccount.IsDisabled,
            quotaKind,
            quotaBytes,
            storageUsage,
            quotaBytes is { } limit && storageUsage.TotalBytes >= limit * NearQuotaShare,
            userAccount.Created,
            userAccount.LastActive,
            userAccount.SignInPluginKey,
            userAccount.ExternalId);
    }
}
