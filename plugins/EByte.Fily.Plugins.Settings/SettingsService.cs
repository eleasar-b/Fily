using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Contracts.Settings;
using EByte.Fily.Plugins.Settings.Api;
using EByte.Fily.Plugins.Settings.Storage;

namespace EByte.Fily.Plugins.Settings;

/// <summary>Shows the settings the loaded plug-ins declare and saves new values for all pods.</summary>
public sealed class SettingsService
{
    private readonly IEventBus _eventBus;
    private readonly SettingsStore _settingsStore;
    private readonly ISettingsLayer _settingsLayer;
    private readonly SettingsSync _settingsSync;

    /// <summary>Creates the service.</summary>
    /// <param name="eventBus">The event bus.</param>
    /// <param name="settingsStore">The saved values.</param>
    /// <param name="settingsLayer">The host's settings page layer.</param>
    /// <param name="settingsSync">Applies saved values to this pod.</param>
    public SettingsService(IEventBus eventBus, SettingsStore settingsStore, ISettingsLayer settingsLayer, SettingsSync settingsSync)
    {
        _eventBus = eventBus;
        _settingsStore = settingsStore;
        _settingsLayer = settingsLayer;
        _settingsSync = settingsSync;
    }

    /// <summary>Returns every section with a setting, with the values this pod has.</summary>
    /// <returns>The sections.</returns>
    public IReadOnlyList<SettingsSectionResponse> GetSections()
    {
        return _settingsLayer.Sections
            .Where(s => s.Settings.Count > 0)
            .Select(s => new SettingsSectionResponse(s.PluginKey, s.Section, s.Title, s.Stage, s.Settings.Select(ToField).ToList(), s.Action))
            .ToList();
    }

    /// <summary>
    /// Checks and saves new values for some settings of one section, all or none, then applies them
    /// on this pod and tells the other pods.
    /// </summary>
    /// <param name="section">The configuration section, such as <c>Fily:S3Blobs</c>.</param>
    /// <param name="values">The new values by configuration key; <see langword="null"/> resets one.</param>
    /// <param name="userAccount">Who saves them.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the values are saved.</returns>
    /// <exception cref="ProblemException">There is no such section, or some values cannot be saved.</exception>
    public async Task SaveAsync(string section, IReadOnlyDictionary<string, string?> values, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var settingsSection = _settingsLayer.Sections.FirstOrDefault(s => string.Equals(s.Section, section, StringComparison.OrdinalIgnoreCase))
            ?? throw new ProblemException(FilyProblems.NotFound);
        var problems = new List<FieldProblem>();
        var changes = new Dictionary<SettingDefinition, string?>();
        foreach (var (key, value) in values)
        {
            var settingDefinition = settingsSection.Settings.FirstOrDefault(d => string.Equals(d.Key, key, StringComparison.OrdinalIgnoreCase));
            if (settingDefinition is null)
            {
                problems.Add(new FieldProblem(key, SettingsProblems.UnknownSetting, new ProblemParameter("key", key)));
            }
            else if (settingDefinition.IsSecret && value == "")
            {
                // An empty secret field keeps the saved secret; a reset (null) removes it.
                continue;
            }
            else if (settingDefinition.IsBootstrap)
            {
                problems.Add(new FieldProblem(
                    settingDefinition.Key,
                    SettingsProblems.DeploymentOnly,
                    new ProblemParameter("title", settingDefinition.Title),
                    new ProblemParameter("variable", settingDefinition.Key.Replace(":", "__", StringComparison.Ordinal))));
            }
            else if (_settingsLayer.Describe(settingDefinition.Key).LockedBy is { } lockedBy)
            {
                problems.Add(new FieldProblem(settingDefinition.Key, SettingsProblems.Locked, new ProblemParameter("title", settingDefinition.Title), new ProblemParameter("source", lockedBy)));
            }
            else
            {
                changes[settingDefinition] = value;
            }
        }

        if (problems.Count == 0)
        {
            problems.AddRange(_settingsLayer.Validate(settingsSection.Section, changes.ToDictionary(c => c.Key.Key, c => c.Value)));
        }

        if (problems.Count > 0)
        {
            throw new ProblemException([.. problems]);
        }

        if (changes.Count == 0)
        {
            return;
        }

        var saved = changes.Where(c => c.Value is not null)
            .Select(c => (c.Key.Key, c.Key.IsSecret ? _settingsSync.Protect(c.Value!) : c.Value!, c.Key.IsSecret))
            .ToList();
        var removed = changes.Where(c => c.Value is null).Select(c => c.Key.Key).ToList();
        var version = await _settingsStore.SaveAsync(saved, removed, userAccount.Name, cancellationToken);
        await _settingsSync.ReloadAsync(cancellationToken);
        await _eventBus.PublishAsync(SettingsSync.ChangedTopic, $"{{\"version\":{version}}}", cancellationToken);
    }

    private SettingFieldResponse ToField(SettingDefinition settingDefinition)
    {
        var settingValue = _settingsLayer.Describe(settingDefinition.Key);
        return new SettingFieldResponse(
            settingDefinition.Key,
            settingDefinition.Title,
            settingDefinition.Description,
            settingDefinition.Type,
            settingDefinition.Choices,
            settingDefinition.DefaultValue,
            settingDefinition.IsSecret ? null : settingValue.Value ?? settingDefinition.DefaultValue,
            settingValue.Source != SettingSource.Default,
            settingValue.Source,
            settingValue.LockedBy,
            settingDefinition.Key.Replace(":", "__", StringComparison.Ordinal),
            settingDefinition.IsSecret,
            settingDefinition.RequiresRestart,
            settingDefinition.IsBootstrap,
            settingDefinition.VisibleWhen);
    }
}
