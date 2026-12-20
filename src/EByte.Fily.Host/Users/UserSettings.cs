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

    /// <summary>Gets or sets the group at the identity provider whose members administer Fily.</summary>
    [Setting("Admin group", Description = "Members of this group at the identity provider administer Fily.")]
    [Bootstrap]
    public string AdminGroup { get; set; } = DefaultAdminGroup;

    /// <summary>Gets or sets the storage each account may use unless an administrator set its own, such as <c>50Gi</c>; empty for no limit.</summary>
    [Setting("Default quota", Description = "Storage each person may use unless an administrator sets their own quota, as in Kubernetes: 50Gi (1024-based) or 50G (1000-based). Empty for no limit.")]
    [ByteSize]
    public string? DefaultQuota { get; set; }

    /// <summary>Gets the default quota in bytes; <see langword="null"/> for no limit.</summary>
    public long? DefaultQuotaBytes => ByteSize.TryParse(DefaultQuota ?? "", out var bytes) ? bytes : null;
}
