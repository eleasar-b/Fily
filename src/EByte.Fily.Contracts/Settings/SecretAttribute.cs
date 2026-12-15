namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// Marks a setting whose value is secret, such as a password. Fily stores it encrypted with Data
/// Protection and never sends it to the browser; the settings page can only replace it.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class SecretAttribute : Attribute
{
}
