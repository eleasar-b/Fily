namespace EByte.Fily.Host.Tests;

/// <summary>The figures of <c>/api/admin/users/summary</c>.</summary>
/// <param name="Users">The number of accounts.</param>
/// <param name="Admins">The administrators.</param>
/// <param name="Disabled">The disabled accounts.</param>
/// <param name="NearQuota">The accounts near or over their quota.</param>
/// <param name="Groups">The number of groups.</param>
/// <param name="UsedBytes">The storage all accounts use.</param>
/// <param name="DefaultQuotaBytes">The default quota.</param>
/// <param name="OnDefaultQuota">The accounts on the default quota.</param>
internal sealed record AdminUserSummaryResponse(int Users, int Admins, int Disabled, int NearQuota, int Groups, long UsedBytes, long? DefaultQuotaBytes, int OnDefaultQuota);
