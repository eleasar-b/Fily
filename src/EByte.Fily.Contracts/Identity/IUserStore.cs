using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Identity;

/// <summary>
/// Stores the people who have signed in. Exactly one plug-in provides it; every pod of a deployment
/// uses the same store.
/// </summary>
[FilyRole("Fily.MetadataStore", "Metadata store", RoleCardinality.ExactlyOne)]
public interface IUserStore
{
    /// <summary>
    /// Returns the account with the same <see cref="UserAccount.SignInPluginKey"/> and <see cref="UserAccount.ExternalId"/>,
    /// or adds <paramref name="userAccount"/> if there is none. Two pods that add the same person at
    /// once get the same account.
    /// </summary>
    /// <param name="userAccount">The account to add if the person is new.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The stored account.</returns>
    Task<UserAccount> GetOrAddUserAsync(UserAccount userAccount, CancellationToken cancellationToken);

    /// <summary>Returns an account by id.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The account, or <see langword="null"/> if there is none with that id.</returns>
    Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Returns accounts by id; unknown ids are left out.</summary>
    /// <param name="userIds">The accounts' ids.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The accounts, in no particular order.</returns>
    Task<IReadOnlyList<UserAccount>> GetUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Returns every account.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The accounts, by name.</returns>
    Task<IReadOnlyList<UserAccount>> GetAllUsersAsync(CancellationToken cancellationToken);

    /// <summary>Finds accounts whose name or email contains <paramref name="query"/>, ignoring case.</summary>
    /// <param name="query">The text to look for.</param>
    /// <param name="limit">The most accounts to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The accounts, by name.</returns>
    Task<IReadOnlyList<UserAccount>> SearchUsersAsync(string query, int limit, CancellationToken cancellationToken);

    /// <summary>Finds groups that any account belongs to and whose name contains <paramref name="query"/>, ignoring case.</summary>
    /// <param name="query">The text to look for.</param>
    /// <param name="limit">The most groups to return.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The group names, sorted.</returns>
    Task<IReadOnlyList<string>> SearchGroupsAsync(string query, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Saves what the identity provider says about an account: name, email, groups and
    /// <see cref="UserAccount.IsAdmin"/>. Leaves everything else as stored.
    /// </summary>
    /// <param name="userAccount">The account, with the id of a stored one.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the account is saved.</returns>
    Task UpdateProfileAsync(UserAccount userAccount, CancellationToken cancellationToken);

    /// <summary>
    /// Saves what an administrator sets on an account: <see cref="UserAccount.QuotaBytes"/> and
    /// <see cref="UserAccount.IsDisabled"/>. Leaves everything else as stored.
    /// </summary>
    /// <param name="userAccount">The account, with the id of a stored one.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the account is saved.</returns>
    Task UpdateSettingsAsync(UserAccount userAccount, CancellationToken cancellationToken);

    /// <summary>Saves when the person last used Fily; leaves everything else as stored.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="lastActive">When the person last used Fily.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the time is saved.</returns>
    Task SetLastActiveAsync(Guid userId, DateTimeOffset lastActive, CancellationToken cancellationToken);
}
