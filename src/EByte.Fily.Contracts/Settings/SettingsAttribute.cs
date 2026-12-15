namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// Marks a plug-in's options class whose properties administrators may see and change on the settings
/// page. Fily reads the class when the plug-in loads; the plug-in keeps reading its settings through
/// <c>IConfiguration</c> or <c>IOptions</c>, as before.
/// </summary>
/// <remarks>
/// Each public property with a <see cref="SettingAttribute"/> becomes one setting under
/// <see cref="Section"/>, such as <c>Fily:S3Blobs:PartSizeMiB</c>. The property's initial value is
/// the default, so the class needs a parameterless constructor. Validate with DataAnnotations such as
/// <c>[Range]</c>; Fily checks them before it saves a value.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SettingsAttribute : Attribute
{
    /// <summary>Marks an options class.</summary>
    /// <param name="section">The configuration section the class binds to, such as <c>Fily:S3Blobs</c>.</param>
    public SettingsAttribute(string section)
    {
        Section = section;
    }

    /// <summary>Gets the configuration section the class binds to.</summary>
    public string Section { get; }

    /// <summary>Gets or sets the heading of the section on the settings page; the plug-in's name if not set.</summary>
    public string? Title { get; set; }
}
