namespace EByte.Fily.TestPlugins.SettingsProbe;

/// <summary>A body with a number, to send values that do not fit.</summary>
/// <param name="Limit">The number.</param>
public sealed record SettingsProbeRequest(int? Limit);
