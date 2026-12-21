using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Host.Tests;

/// <summary>An account as <c>/api/admin/users</c> returns it.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Name">The name.</param>
/// <param name="Groups">The groups.</param>
/// <param name="IsAdmin">Whether the person administers Fily.</param>
/// <param name="IsDisabled">Whether the account is disabled.</param>
/// <param name="Quota">Where the quota comes from: Default, Custom or NoLimit.</param>
/// <param name="QuotaBytes">The quota that applies.</param>
/// <param name="Storage">The storage the account uses.</param>
/// <param name="IsNearQuota">Whether the account is near its quota.</param>
/// <param name="SignInPluginKey">The sign-in plug-in.</param>
internal sealed record AdminUserResponse(Guid Id, string Name, string[] Groups, bool IsAdmin, bool IsDisabled, string Quota, long? QuotaBytes, StorageUsage Storage, bool IsNearQuota, string SignInPluginKey);
