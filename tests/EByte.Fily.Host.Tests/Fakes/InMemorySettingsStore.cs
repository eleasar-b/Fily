using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>Keeps the settings page's values in memory, in place of the PostgreSQL plug-in.</summary>
internal sealed class InMemorySettingsStore : ISettingsStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, StoredSetting> _settings = new(StringComparer.OrdinalIgnoreCase);
    private long _version;

    /// <inheritdoc />
    public Task<StoredSettings> LoadAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(new StoredSettings(_version, [.. _settings.Values]));
        }
    }

    /// <inheritdoc />
    public Task<long> SaveAsync(IReadOnlyList<StoredSetting> saved, IReadOnlyList<string> removed, string changedBy, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            foreach (var storedSetting in saved)
            {
                _settings[storedSetting.Key] = storedSetting;
            }

            foreach (var key in removed)
            {
                _settings.Remove(key);
            }

            return Task.FromResult(++_version);
        }
    }
}
