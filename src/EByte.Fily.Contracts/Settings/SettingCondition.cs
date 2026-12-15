namespace EByte.Fily.Contracts.Settings;

/// <summary>When a setting is shown: while another setting has a value (<see cref="VisibleWhenAttribute"/>).</summary>
/// <param name="Key">The other setting's configuration key.</param>
/// <param name="Value">The value it must have, as configuration text, such as <c>true</c>.</param>
public sealed record SettingCondition(string Key, string Value);
