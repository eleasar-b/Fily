using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Plugins.Settings.Api;

/// <summary>The settings of one options class, a section on the settings page.</summary>
/// <param name="PluginKey">The plug-in that declares them.</param>
/// <param name="Section">The configuration section, such as <c>Fily:S3Blobs</c>; the address to save them at.</param>
/// <param name="Title">The heading.</param>
/// <param name="Stage">The plug-in's load phase.</param>
/// <param name="Settings">The settings.</param>
/// <param name="Action">The section's button; <see langword="null"/> for none.</param>
public sealed record SettingsSectionResponse(string PluginKey, string Section, string Title, PluginStage Stage, IReadOnlyList<SettingFieldResponse> Settings, SettingsAction? Action);
