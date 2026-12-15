namespace EByte.Fily.Host.Settings;

/// <summary>
/// The configuration layer of the values saved on the settings page. It starts empty; the settings
/// plug-in fills it through <see cref="SettingsLayer.Apply"/>.
/// </summary>
internal sealed class SettingsConfigurationProvider : ConfigurationProvider
{
    /// <summary>Gets a copy of the values the layer holds now.</summary>
    /// <returns>The values by configuration key.</returns>
    public IReadOnlyDictionary<string, string?> Snapshot()
    {
        return new Dictionary<string, string?>(Data, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Replaces every value and tells the readers of the configuration.</summary>
    /// <param name="values">The new values by configuration key.</param>
    public void Replace(IReadOnlyDictionary<string, string> values)
    {
        Data = values.ToDictionary(v => v.Key, string? (v) => v.Value, StringComparer.OrdinalIgnoreCase);
        OnReload();
    }
}
