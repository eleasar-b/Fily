namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// Keeps the values saved on the settings page, for all pods. The database plug-in implements it;
/// the host gets it from <see cref="IFilyStores.Settings"/>. The store keeps text: encrypting secrets
/// is the caller's job.
/// </summary>
public interface ISettingsStore
{
    /// <summary>Loads every saved value and the version they belong to.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The saved values.</returns>
    Task<StoredSettings> LoadAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves or removes values in one transaction and raises the version by one. Saves from several
    /// pods run one after another.
    /// </summary>
    /// <param name="saved">The values to add or replace.</param>
    /// <param name="removed">The keys whose values to remove; keys without a value are ignored.</param>
    /// <param name="changedBy">Who saved them, such as the account's name; kept with each value.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new version.</returns>
    Task<long> SaveAsync(IReadOnlyList<StoredSetting> saved, IReadOnlyList<string> removed, string changedBy, CancellationToken cancellationToken);
}
