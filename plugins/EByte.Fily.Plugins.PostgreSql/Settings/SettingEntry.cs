namespace EByte.Fily.Plugins.PostgreSql.Settings;

/// <summary>A value saved on the settings page.</summary>
internal sealed class SettingEntry
{
    /// <summary>Gets or sets the configuration key, such as <c>Fily:S3Blobs:PartSizeMiB</c>.</summary>
    public required string Key { get; set; }

    /// <summary>Gets or sets the value; for a secret, the text Data Protection made of it.</summary>
    public required string Value { get; set; }

    /// <summary>Gets or sets a value indicating whether <see cref="Value"/> is encrypted.</summary>
    public bool IsSecret { get; set; }

    /// <summary>Gets or sets who saved the value.</summary>
    public required string UpdatedBy { get; set; }

    /// <summary>Gets or sets when the value was saved.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
