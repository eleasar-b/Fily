namespace EByte.Fily.Contracts.Identity;

/// <summary>
/// A person who has signed in to Fily at least once. Fily creates the account at the first sign-in
/// and keeps its name, email, groups and admin flag in step with the identity provider's claims.
/// </summary>
/// <param name="Id">Fily's id of the person; it owns their files and appears in grants.</param>
/// <param name="Issuer">The identity provider that signs the person in.</param>
/// <param name="Subject">The identity provider's id of the person, unique per <paramref name="Issuer"/>.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address, if the identity provider gives one.</param>
/// <param name="Groups">The person's groups at the identity provider, sorted.</param>
/// <param name="IsAdmin">Whether the person administers Fily (member of the configured admin group).</param>
/// <param name="IsDisabled">Whether an administrator has disabled the account; a disabled person cannot use Fily.</param>
/// <param name="QuotaBytes">The storage the person may use; <see langword="null"/> for the deployment's default quota.</param>
/// <param name="Created">When the person first signed in.</param>
public sealed record UserAccount(
    Guid Id,
    string Issuer,
    string Subject,
    string Name,
    string? Email,
    IReadOnlyList<string> Groups,
    bool IsAdmin,
    bool IsDisabled,
    long? QuotaBytes,
    DateTimeOffset Created);
