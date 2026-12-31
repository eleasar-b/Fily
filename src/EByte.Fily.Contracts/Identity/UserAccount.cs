namespace EByte.Fily.Contracts.Identity;

/// <summary>
/// A person who has signed in to Fily at least once. Fily creates the account at the first sign-in
/// and keeps its name, email, groups and admin flag in step with what the sign-in plug-in reports.
/// </summary>
/// <param name="Id">Fily's id of the person; it owns their files and appears in grants.</param>
/// <param name="SignInPluginKey">Key of the sign-in plug-in that signs the person in, such as <c>EByte.Fily.SignIn.Oidc</c>.</param>
/// <param name="ExternalId">The sign-in plug-in's id of the person, unique per <paramref name="SignInPluginKey"/>.</param>
/// <param name="Name">The name to show.</param>
/// <param name="Email">The email address, if the identity provider gives one.</param>
/// <param name="Groups">The person's groups at the identity provider, sorted.</param>
/// <param name="IsAdmin">Whether the person administers Fily (member of the configured admin group).</param>
/// <param name="IsDisabled">Whether an administrator has disabled the account; a disabled person cannot use Fily.</param>
/// <param name="Quota">The storage the person may use.</param>
/// <param name="Created">When the person first signed in.</param>
/// <param name="LastActive">When the person last used Fily: the latest <see cref="UserSession.LastActive"/> of their sessions.</param>
public sealed record UserAccount(
    Guid Id,
    string SignInPluginKey,
    string ExternalId,
    string Name,
    string? Email,
    IReadOnlyList<string> Groups,
    bool IsAdmin,
    bool IsDisabled,
    Quota Quota,
    DateTimeOffset Created,
    DateTimeOffset LastActive)
{
    // EF Core cannot pass a complex property such as Quota to a constructor; it sets it after this one.
    private UserAccount(Guid id, string signInPluginKey, string externalId, string name, string? email, IReadOnlyList<string> groups, bool isAdmin, bool isDisabled, DateTimeOffset created, DateTimeOffset lastActive)
        : this(id, signInPluginKey, externalId, name, email, groups, isAdmin, isDisabled, Quota.Default, created, lastActive)
    {
    }
}
