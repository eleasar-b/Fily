namespace EByte.Fily.Host.Users;

/// <summary>The figures at the top of the administration page.</summary>
/// <param name="Users">The number of accounts.</param>
/// <param name="Admins">The accounts that administer Fily.</param>
/// <param name="Disabled">The disabled accounts.</param>
/// <param name="NearQuota">The accounts near or over their quota.</param>
/// <param name="Groups">The number of groups.</param>
/// <param name="UsedBytes">The storage all accounts use, trash and unfinished uploads included.</param>
/// <param name="DefaultQuotaBytes">The default quota; <see langword="null"/> for no limit.</param>
/// <param name="OnDefaultQuota">The accounts the default quota applies to.</param>
internal sealed record AdminUserSummary(int Users, int Admins, int Disabled, int NearQuota, int Groups, long UsedBytes, long? DefaultQuotaBytes, int OnDefaultQuota);
