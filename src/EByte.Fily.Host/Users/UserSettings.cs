using System.ComponentModel.DataAnnotations;
using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Host.Users;

/// <summary>
/// The settings of accounts and quotas, below <c>Fily:Users</c>, in the host's own section of the
/// settings page. Only the deployment sets the admin group: a wrong value would lock every administrator out.
/// </summary>
[Settings(Section, Title = "Users")]
internal sealed class UserSettings
{
    /// <summary>The configuration section.</summary>
    public const string Section = "Fily:Users";

    /// <summary>The admin group if none is configured.</summary>
    public const string DefaultAdminGroup = "fily-admins";

    private const long BytesPerGigabyte = 1L << 30;

    /// <summary>Gets or sets the group at the identity provider whose members administer Fily.</summary>
    [Setting("Admin group", Description = "Members of this group at the identity provider administer Fily.")]
    [Bootstrap]
    public string AdminGroup { get; set; } = DefaultAdminGroup;

    /// <summary>Gets or sets the storage each account may use unless an administrator set its own; <see langword="null"/> for no limit.</summary>
    [Setting("Default quota (GB)", Description = "Storage each person may use unless an administrator sets their own quota. Empty for no limit.")]
    [Range(typeof(decimal), "0", "1000000000")]
    public decimal? DefaultQuotaGigabytes { get; set; }

    /// <summary>Gets the default quota in bytes; <see langword="null"/> for no limit.</summary>
    public long? DefaultQuotaBytes => DefaultQuotaGigabytes is { } gigabytes ? (long)Math.Round(gigabytes * BytesPerGigabyte) : null;
}
