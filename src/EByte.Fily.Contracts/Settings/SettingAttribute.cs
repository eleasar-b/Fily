namespace EByte.Fily.Contracts.Settings;

/// <summary>Shows a property of a <see cref="SettingsAttribute"/> class on the settings page.</summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class SettingAttribute : Attribute
{
    /// <summary>Marks a setting.</summary>
    /// <param name="title">The setting's name on the settings page, such as <c>Part size (MiB)</c>.</param>
    public SettingAttribute(string title)
    {
        Title = title;
    }

    /// <summary>Gets the setting's name on the settings page.</summary>
    public string Title { get; }

    /// <summary>Gets or sets one or two sentences under the name that say what the setting does.</summary>
    public string? Description { get; set; }
}
