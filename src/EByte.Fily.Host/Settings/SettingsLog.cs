namespace EByte.Fily.Host.Settings;

/// <summary>Log messages of the settings layer.</summary>
internal static partial class SettingsLog
{
    /// <summary>Logs that a plug-in is reloaded because a setting it reads at start changed.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="pluginKey">The plug-in.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Reloading plug-in {PluginKey}: a setting it reads at start changed.")]
    public static partial void ReloadingPlugin(ILogger logger, string pluginKey);

    /// <summary>Logs that a plug-in could not be reloaded.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="pluginKey">The plug-in.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "Plug-in {PluginKey} could not be reloaded with the new settings.")]
    public static partial void ReloadFailed(ILogger logger, Exception exception, string pluginKey);

    /// <summary>Logs that the settings of a plug-in could not be read.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="pluginKey">The plug-in.</param>
    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "The settings classes of plug-in {PluginKey} could not be read; its settings do not appear on the settings page.")]
    public static partial void SchemaUnreadable(ILogger logger, Exception exception, string pluginKey);
}
