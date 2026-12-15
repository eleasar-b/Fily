namespace EByte.Fily.Contracts.Settings;

/// <summary>One setting a plug-in declares, read from its options class; plain data, so it keeps no plug-in alive.</summary>
/// <param name="Key">The configuration key, such as <c>Fily:S3Blobs:PartSizeMiB</c>.</param>
/// <param name="Title">The name on the settings page.</param>
/// <param name="Description">What the setting does, if the plug-in says.</param>
/// <param name="Type">What kind of value it takes.</param>
/// <param name="Choices">The allowed values of a <see cref="SettingType.Choice"/>; empty otherwise.</param>
/// <param name="DefaultValue">The value when nobody sets one, as configuration text; <see langword="null"/> for none.</param>
/// <param name="IsSecret">Whether the value is secret (<see cref="SecretAttribute"/>).</param>
/// <param name="RequiresRestart">Whether a change reloads the plug-in (<see cref="RequiresRestartAttribute"/>).</param>
/// <param name="IsBootstrap">Whether only the deployment may set it (<see cref="BootstrapAttribute"/>).</param>
/// <param name="VisibleWhen">When the page shows it; <see langword="null"/> for always (<see cref="VisibleWhenAttribute"/>).</param>
public sealed record SettingDefinition(
    string Key,
    string Title,
    string? Description,
    SettingType Type,
    IReadOnlyList<string> Choices,
    string? DefaultValue,
    bool IsSecret,
    bool RequiresRestart,
    bool IsBootstrap,
    SettingCondition? VisibleWhen);
