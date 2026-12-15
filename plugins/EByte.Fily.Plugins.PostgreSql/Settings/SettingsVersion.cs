namespace EByte.Fily.Plugins.PostgreSql.Settings;

/// <summary>The one row that counts the saves on the settings page.</summary>
internal sealed class SettingsVersion
{
    /// <summary>The id of the one row.</summary>
    public const int RowId = 1;

    /// <summary>Gets or sets the row's id; always <see cref="RowId"/>.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the number of saves so far.</summary>
    public long Version { get; set; }
}
