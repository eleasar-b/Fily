namespace EByte.Fily.Plugins.Settings.Api;

/// <summary>New values for some settings of one section.</summary>
/// <param name="Values">The new values by configuration key; <see langword="null"/> resets a setting to the value below the settings page, such as its default.</param>
public sealed record SaveSettingsRequest(IReadOnlyDictionary<string, string?> Values);
