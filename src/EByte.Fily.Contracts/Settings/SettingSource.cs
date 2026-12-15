namespace EByte.Fily.Contracts.Settings;

/// <summary>Where the value of a setting comes from, from lowest to highest precedence.</summary>
public enum SettingSource
{
    /// <summary>Nobody set it: the plug-in's default applies.</summary>
    Default = 0,

    /// <summary>A settings file in the image, such as <c>appsettings.json</c>; the settings page may override it.</summary>
    File = 1,

    /// <summary>The settings page.</summary>
    Ui = 2,

    /// <summary>The deployment (environment variables, Helm values, command line); the settings page cannot change it.</summary>
    Deployment = 3,
}
