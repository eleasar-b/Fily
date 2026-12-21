using EByte.Fily.Contracts.Settings;

namespace EByte.Fily.Plugins.Settings.Api;

/// <summary>One setting on the settings page.</summary>
/// <param name="Key">The configuration key, such as <c>Fily:S3Blobs:PartSizeMiB</c>.</param>
/// <param name="Title">The name to show.</param>
/// <param name="Description">What the setting does, if the plug-in says.</param>
/// <param name="Type">What kind of value it takes.</param>
/// <param name="Choices">The allowed values of a choice.</param>
/// <param name="DefaultValue">The value when nobody sets one.</param>
/// <param name="Value">The current value; always <see langword="null"/> for a secret.</param>
/// <param name="IsSet">Whether the setting has a value other than the default, which tells whether a secret is set.</param>
/// <param name="Source">Where the value comes from.</param>
/// <param name="LockedBy">What sets it in the deployment, such as an environment variable; <see langword="null"/> when the page may change it.</param>
/// <param name="EnvironmentVariable">The environment variable that would set it, such as <c>Fily__S3Blobs__PartSizeMiB</c>.</param>
/// <param name="IsSecret">Whether the value is secret.</param>
/// <param name="RequiresRestart">Whether a change reloads the plug-in.</param>
/// <param name="IsBootstrap">Whether only the deployment may set it.</param>
/// <param name="VisibleWhen">When to show it: while another setting of the section has a value; <see langword="null"/> for always.</param>
public sealed record SettingFieldResponse(
    string Key,
    string Title,
    string? Description,
    SettingType Type,
    IReadOnlyList<string> Choices,
    string? DefaultValue,
    string? Value,
    bool IsSet,
    SettingSource Source,
    string? LockedBy,
    string EnvironmentVariable,
    bool IsSecret,
    bool RequiresRestart,
    bool IsBootstrap,
    SettingCondition? VisibleWhen);
