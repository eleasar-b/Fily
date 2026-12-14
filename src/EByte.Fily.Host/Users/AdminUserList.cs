namespace EByte.Fily.Host.Users;

/// <summary>Every account, for the administration page.</summary>
/// <param name="DefaultQuotaBytes">The quota of accounts without their own; <see langword="null"/> for no limit.</param>
/// <param name="Users">The accounts, by name.</param>
internal sealed record AdminUserList(long? DefaultQuotaBytes, IReadOnlyList<AdminUser> Users);
