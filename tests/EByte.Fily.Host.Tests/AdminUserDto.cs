namespace EByte.Fily.Host.Tests;

/// <summary>An account as <c>/api/admin/users</c> returns it.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Name">The name.</param>
/// <param name="Groups">The groups.</param>
/// <param name="IsAdmin">Whether the person administers Fily.</param>
/// <param name="IsDisabled">Whether the account is disabled.</param>
/// <param name="QuotaBytes">The account's own quota.</param>
/// <param name="EffectiveQuotaBytes">The quota that applies.</param>
/// <param name="UsedBytes">The bytes the account's files use.</param>
internal sealed record AdminUserDto(Guid Id, string Name, string[] Groups, bool IsAdmin, bool IsDisabled, long? QuotaBytes, long? EffectiveQuotaBytes, long UsedBytes);
