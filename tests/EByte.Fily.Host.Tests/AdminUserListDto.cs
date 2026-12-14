namespace EByte.Fily.Host.Tests;

/// <summary>Every account, as <c>/api/admin/users</c> returns it.</summary>
/// <param name="DefaultQuotaBytes">The default quota.</param>
/// <param name="Users">The accounts.</param>
internal sealed record AdminUserListDto(long? DefaultQuotaBytes, AdminUserDto[] Users);
