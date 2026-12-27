using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// The host's part of the settings, which the settings plug-in uses: the layer of the configuration
/// that holds the values saved on the settings page, between the settings files and the deployment,
/// and what the loaded plug-ins declare.
/// </summary>
public interface ISettingsLayer
{
    /// <summary>Gets the settings the loaded plug-ins declare, ordered by plug-in and section.</summary>
    IReadOnlyList<SettingsSection> Sections { get; }

    /// <summary>Returns the value a setting has and where it comes from.</summary>
    /// <param name="key">The configuration key.</param>
    /// <returns>The value and its source.</returns>
    SettingValue Describe(string key);

    /// <summary>
    /// Checks values against the options class that declares them, together with every other value
    /// the section has now, the way the plug-in would bind them.
    /// </summary>
    /// <param name="section">The configuration section, such as <c>Fily:S3Blobs</c>.</param>
    /// <param name="values">The new values by configuration key; <see langword="null"/> for a value removed from the settings page.</param>
    /// <returns>What is wrong with which setting, by configuration key; empty when the values are fine.</returns>
    IReadOnlyList<FieldProblem> Validate(string section, IReadOnlyDictionary<string, string?> values);

    /// <summary>
    /// Replaces the values of the settings page layer on this pod. Readers of <c>IConfiguration</c> and
    /// <c>IOptionsMonitor</c> see them at once; feature plug-ins with a changed
    /// <see cref="RequiresRestartAttribute"/> setting are reloaded in the background.
    /// </summary>
    /// <param name="values">Every value saved on the settings page, decrypted, by configuration key.</param>
    void Apply(IReadOnlyDictionary<string, string> values);
}
