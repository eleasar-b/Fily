namespace EByte.Fily.Contracts.Settings;

/// <summary>The settings one options class of a loaded plug-in declares.</summary>
/// <param name="PluginKey">The key of the plug-in that declares them.</param>
/// <param name="Section">The configuration section, such as <c>Fily:S3Blobs</c>.</param>
/// <param name="Title">The heading on the settings page.</param>
/// <param name="Stage">The plug-in's load phase.</param>
/// <param name="Settings">The settings, in the order of the class's properties.</param>
/// <param name="Action">The section's button; <see langword="null"/> for none.</param>
public sealed record SettingsSection(string PluginKey, string Section, string Title, PluginStage Stage, IReadOnlyList<SettingDefinition> Settings, SettingsAction? Action);
