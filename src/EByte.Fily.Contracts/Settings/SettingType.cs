namespace EByte.Fily.Contracts.Settings;

/// <summary>What kind of value a setting takes, from the type of its property.</summary>
public enum SettingType
{
    /// <summary>Any text.</summary>
    Text = 0,

    /// <summary>A whole number.</summary>
    WholeNumber = 1,

    /// <summary>A number with a fraction.</summary>
    Number = 2,

    /// <summary>On or off.</summary>
    Boolean = 3,

    /// <summary>One of <see cref="SettingDefinition.Choices"/>, from an enum.</summary>
    Choice = 4,
}
