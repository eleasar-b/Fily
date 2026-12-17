namespace EByte.Fily.Plugins.Settings.Storage;

/// <summary>A value an administrator saved on the settings page.</summary>
/// <param name="Key">The configuration key, such as <c>Fily:S3Blobs:PartSizeMiB</c>.</param>
/// <param name="Value">The value as configuration text; for a secret, the text Data Protection made of it.</param>
/// <param name="IsSecret">Whether <paramref name="Value"/> is encrypted.</param>
/// <param name="UpdatedBy">Who saved it.</param>
/// <param name="UpdatedAt">When it was saved.</param>
public sealed record SavedSetting(string Key, string Value, bool IsSecret, string UpdatedBy, DateTimeOffset UpdatedAt);
