using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Host.Users;

/// <summary>An account as the administration page shows it.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address, if known.</param>
/// <param name="Groups">The groups at the identity provider, sorted.</param>
/// <param name="IsAdmin">Whether the person administers Fily.</param>
/// <param name="IsDisabled">Whether the account is disabled.</param>
/// <param name="Quota">Where the quota comes from.</param>
/// <param name="QuotaBytes">The quota that applies; <see langword="null"/> for no limit.</param>
/// <param name="Storage">The storage the account uses, split by kind.</param>
/// <param name="IsNearQuota">Whether the account uses <see cref="AdminUsers.NearQuotaShare"/> of its quota or more.</param>
/// <param name="Created">When the person first signed in.</param>
/// <param name="LastActive">When the person last used Fily.</param>
/// <param name="SignInPluginKey">The sign-in plug-in that signs the person in.</param>
/// <param name="ExternalId">The sign-in plug-in's id of the person.</param>
internal sealed record AdminUser(
    Guid Id,
    string Name,
    string? Email,
    IReadOnlyList<string> Groups,
    bool IsAdmin,
    bool IsDisabled,
    QuotaKind Quota,
    long? QuotaBytes,
    StorageUsage Storage,
    bool IsNearQuota,
    DateTimeOffset Created,
    DateTimeOffset LastActive,
    string SignInPluginKey,
    string ExternalId);
