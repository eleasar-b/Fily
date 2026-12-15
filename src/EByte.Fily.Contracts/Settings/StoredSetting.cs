namespace EByte.Fily.Contracts.Settings;

/// <summary>A value an administrator saved on the settings page.</summary>
/// <param name="Key">The configuration key, such as <c>Fily:S3Blobs:PartSizeMiB</c>.</param>
/// <param name="Value">The value as configuration text; for a secret, the text Data Protection made of it.</param>
/// <param name="IsSecret">Whether <paramref name="Value"/> is encrypted.</param>
public sealed record StoredSetting(string Key, string Value, bool IsSecret);
