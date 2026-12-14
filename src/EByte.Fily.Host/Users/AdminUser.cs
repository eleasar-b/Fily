namespace EByte.Fily.Host.Users;

/// <summary>An account as the administration page shows it.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address, if known.</param>
/// <param name="Groups">The groups at the identity provider.</param>
/// <param name="IsAdmin">Whether the person administers Fily.</param>
/// <param name="IsDisabled">Whether the account is disabled.</param>
/// <param name="QuotaBytes">The account's own quota; <see langword="null"/> if it has the default.</param>
/// <param name="EffectiveQuotaBytes">The quota that applies; <see langword="null"/> for no limit.</param>
/// <param name="UsedBytes">The bytes the account's files use.</param>
/// <param name="Created">When the person first signed in.</param>
internal sealed record AdminUser(
    Guid Id,
    string Name,
    string? Email,
    IReadOnlyList<string> Groups,
    bool IsAdmin,
    bool IsDisabled,
    long? QuotaBytes,
    long? EffectiveQuotaBytes,
    long UsedBytes,
    DateTimeOffset Created);
