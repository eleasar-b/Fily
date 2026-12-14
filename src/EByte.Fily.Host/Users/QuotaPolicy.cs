using System.Globalization;
using EByte.Fily.Contracts.Identity;

namespace EByte.Fily.Host.Users;

/// <summary>Decides how much storage an account may use.</summary>
internal sealed class QuotaPolicy : IQuotaPolicy
{
    /// <summary>Creates the policy.</summary>
    /// <param name="configuration">The application's configuration, for the default quota.</param>
    public QuotaPolicy(IConfiguration configuration)
    {
        var value = configuration[UserSettings.DefaultQuotaBytes];
        if (!string.IsNullOrWhiteSpace(value))
        {
            DefaultQuotaBytes = long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var bytes)
                ? bytes
                : throw new InvalidOperationException($"{UserSettings.DefaultQuotaBytes} must be a number of bytes, not '{value}'.");
        }
    }

    /// <summary>Gets the quota of accounts without their own; <see langword="null"/> for no limit.</summary>
    public long? DefaultQuotaBytes { get; }

    /// <inheritdoc />
    public long? GetQuotaBytes(UserAccount userAccount)
    {
        return userAccount.QuotaBytes ?? DefaultQuotaBytes;
    }
}
