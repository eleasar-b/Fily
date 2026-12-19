using EByte.Fily.Contracts.Identity;
using Microsoft.Extensions.Options;

namespace EByte.Fily.Host.Users;

/// <summary>Decides how much storage an account may use. A new default quota applies at once.</summary>
internal sealed class QuotaPolicy : IQuotaPolicy
{
    private readonly IOptionsMonitor<UserSettings> _userSettings;

    /// <summary>Creates the policy.</summary>
    /// <param name="userSettings">The settings of accounts, for the default quota.</param>
    public QuotaPolicy(IOptionsMonitor<UserSettings> userSettings)
    {
        _userSettings = userSettings;
    }

    /// <summary>Gets the quota of accounts without their own; <see langword="null"/> for no limit.</summary>
    public long? DefaultQuotaBytes => _userSettings.CurrentValue.DefaultQuotaBytes;

    /// <inheritdoc />
    public long? GetQuotaBytes(UserAccount userAccount)
    {
        return userAccount.QuotaBytes switch
        {
            null => DefaultQuotaBytes,
            UserAccount.NoQuotaLimit => null,
            var quotaBytes => quotaBytes,
        };
    }
}
