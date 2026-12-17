using EByte.Fily.Contracts.Data;

namespace EByte.Fily.Plugins.Settings.Storage;

/// <summary>Keeps the values saved on the settings page in the plug-in's data store, for all pods.</summary>
public sealed class SettingsStore
{
    private const int MaxAttempts = 10;

    private readonly IPluginDataStore _pluginDataStore;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the store.</summary>
    /// <param name="pluginDataStore">The plug-in's data store.</param>
    /// <param name="timeProvider">The clock for the save times.</param>
    public SettingsStore(IPluginDataStore pluginDataStore, TimeProvider timeProvider)
    {
        _pluginDataStore = pluginDataStore;
        _timeProvider = timeProvider;
    }

    /// <summary>Loads every saved value and the version they belong to.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The version (0 before the first save) and the values.</returns>
    public async Task<(long Version, IReadOnlyList<SavedSetting> Values)> LoadAsync(CancellationToken cancellationToken)
    {
        var storedItem = await _pluginDataStore.Collection(SettingsData.Settings).GetAsync(SettingsData.CurrentKey, cancellationToken);
        return storedItem is null ? (0, []) : (storedItem.Version, storedItem.Value.Values);
    }

    /// <summary>Saves or removes values together and raises the version by one; saves from several pods run one after another.</summary>
    /// <param name="saved">The values to add or replace, by key, with whether each is encrypted.</param>
    /// <param name="removed">The keys whose values to remove; keys without a value are ignored.</param>
    /// <param name="changedBy">Who saved them, such as the account's name.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new version.</returns>
    public async Task<long> SaveAsync(IReadOnlyList<(string Key, string Value, bool IsSecret)> saved, IReadOnlyList<string> removed, string changedBy, CancellationToken cancellationToken)
    {
        var collection = _pluginDataStore.Collection(SettingsData.Settings);
        for (var attempt = 1; ; attempt++)
        {
            var storedItem = await collection.GetAsync(SettingsData.CurrentKey, cancellationToken);
            var values = (storedItem?.Value.Values ?? []).ToDictionary(s => s.Key, StringComparer.OrdinalIgnoreCase);
            var now = _timeProvider.GetUtcNow();
            foreach (var (key, value, isSecret) in saved)
            {
                values[key] = new SavedSetting(key, value, isSecret, changedBy, now);
            }

            foreach (var key in removed)
            {
                values.Remove(key);
            }

            try
            {
                var written = await collection.PutAsync(new SavedSettings([.. values.Values.OrderBy(s => s.Key, StringComparer.Ordinal)]), storedItem?.Version ?? 0, cancellationToken);
                return written.Version;
            }
            catch (DataConflictException) when (attempt < MaxAttempts)
            {
                // Another pod saved in between: apply the change to its values.
            }
        }
    }
}
