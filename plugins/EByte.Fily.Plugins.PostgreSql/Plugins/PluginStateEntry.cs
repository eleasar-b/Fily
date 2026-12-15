namespace EByte.Fily.Plugins.PostgreSql.Plugins;

/// <summary>Whether an administrator wants a feature plug-in loaded.</summary>
internal sealed class PluginStateEntry
{
    /// <summary>Gets or sets the plug-in's id.</summary>
    public Guid PluginId { get; set; }

    /// <summary>Gets or sets a value indicating whether the plug-in should be loaded.</summary>
    public bool Loaded { get; set; }

    /// <summary>Gets or sets the number of changes so far.</summary>
    public long Generation { get; set; }

    /// <summary>Gets or sets the generation of the last change that asked for a reload.</summary>
    public long ReloadGeneration { get; set; }

    /// <summary>Gets or sets who made the last change.</summary>
    public required string ChangedBy { get; set; }

    /// <summary>Gets or sets when the last change was made.</summary>
    public DateTimeOffset ChangedAt { get; set; }
}
