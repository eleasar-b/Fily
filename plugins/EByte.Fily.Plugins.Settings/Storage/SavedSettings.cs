namespace EByte.Fily.Plugins.Settings.Storage;

/// <summary>Every value saved on the settings page, kept as one item so that a save changes them together.</summary>
/// <param name="Values">The saved values.</param>
internal sealed record SavedSettings(IReadOnlyList<SavedSetting> Values);
