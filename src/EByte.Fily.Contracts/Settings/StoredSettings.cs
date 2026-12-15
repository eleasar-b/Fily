namespace EByte.Fily.Contracts.Settings;

/// <summary>Every value saved on the settings page, as of one version.</summary>
/// <param name="Version">Grows by one with every save, so pods can tell whether they are up to date.</param>
/// <param name="Settings">The saved values.</param>
public sealed record StoredSettings(long Version, IReadOnlyList<StoredSetting> Settings);
