namespace EByte.Fily.Host.Users;

/// <summary>What an administrator changes on an account.</summary>
/// <param name="QuotaBytes">The account's own quota; <see langword="null"/> for the default.</param>
/// <param name="IsDisabled">Whether the account is disabled.</param>
internal sealed record UpdateUserRequest(long? QuotaBytes, bool IsDisabled);
