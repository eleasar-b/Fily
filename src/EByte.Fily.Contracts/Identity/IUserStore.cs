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

    /// <summary>Sets an account's <see cref="UserAccount.Quota"/> and leaves everything else as stored.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="quota">The quota.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Whether there is an account with that id.</returns>
    Task<bool> SetQuotaAsync(Guid userId, Quota quota, CancellationToken cancellationToken);

    /// <summary>Sets an account's <see cref="UserAccount.IsDisabled"/> and leaves everything else as stored.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="isDisabled">Whether the account is disabled.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Whether there is an account with that id.</returns>
    Task<bool> SetDisabledAsync(Guid userId, bool isDisabled, CancellationToken cancellationToken);

    /// <summary>
    /// Remembers how full an account's storage is. Of several calls with the same level at once, also from
    /// several pods, only one returns <see langword="true"/>.
    /// </summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="storageWarningLevel">The level now.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="true"/> if the level is higher than the remembered one, so the person should hear about it.</returns>
    Task<bool> SetStorageWarningAsync(Guid userId, StorageWarningLevel storageWarningLevel, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the session, or moves its <see cref="UserSession.LastActive"/> forward and updates its client.
    /// Moves the account's <see cref="UserAccount.LastActive"/> forward too, so it stays the latest of its sessions.
    /// </summary>
    /// <param name="userSession">The session; <see cref="UserSession.Created"/> counts only when it is added.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the session is saved.</returns>
    Task TouchSessionAsync(UserSession userSession, CancellationToken cancellationToken);

    /// <summary>Returns a person's sessions, the most recently used first.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The sessions.</returns>
    Task<IReadOnlyList<UserSession>> GetSessionsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Tells whether a session is still recorded. The host asks at every request of a session cookie:
    /// a removed session, such as one the person signed out from another browser, has ended.
    /// </summary>
    /// <param name="sessionId">The session's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="true"/> if the session is recorded.</returns>
    Task<bool> SessionExistsAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Removes a session, for example when the person signs out; does nothing if it is gone already.</summary>
    /// <param name="sessionId">The session's id.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the session is removed.</returns>
    Task RemoveSessionAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Removes the sessions last used before a time, whose cookies have expired.</summary>
    /// <param name="lastActiveBefore">The time.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>How many sessions were removed.</returns>
    Task<int> RemoveIdleSessionsAsync(DateTimeOffset lastActiveBefore, CancellationToken cancellationToken);
}
