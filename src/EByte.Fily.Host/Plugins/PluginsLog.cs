namespace EByte.Fily.Host.Plugins;

/// <summary>Log messages of loading, unloading and reloading plug-ins while Fily runs.</summary>
internal static partial class PluginsLog
{
    /// <summary>Logs that a plug-in folder cannot be read.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="pluginDirectory">The folder.</param>
    /// <param name="error">Why it cannot be read.</param>
    [LoggerMessage(EventId = 401, Level = LogLevel.Error, Message = "Plug-in folder {PluginDirectory} cannot be read: {Error}")]
    public static partial void FolderUnreadable(ILogger logger, string pluginDirectory, string error);

    /// <summary>Logs that plug-ins failed to load.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">The error.</param>
    [LoggerMessage(EventId = 402, Level = LogLevel.Error, Message = "Plug-ins failed to load; they are shown as failed on the plug-ins page.")]
    public static partial void LoadFailed(ILogger logger, Exception exception);

    /// <summary>Logs that a plug-in is unloaded.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="pluginKey">The plug-in.</param>
    [LoggerMessage(EventId = 403, Level = LogLevel.Information, Message = "Unloading plug-in {PluginKey}.")]
    public static partial void Unloading(ILogger logger, string pluginKey);

    /// <summary>Logs that unloaded plug-ins still hold memory.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="pluginKeys">The plug-ins.</param>
    [LoggerMessage(EventId = 404, Level = LogLevel.Warning, Message = "Unloaded plug-ins {PluginKeys} still hold memory; restarting this instance frees it.")]
    public static partial void Leaked(ILogger logger, string pluginKeys);

    /// <summary>Logs that a plug-in is reloaded.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="pluginKey">The plug-in.</param>
    [LoggerMessage(EventId = 405, Level = LogLevel.Information, Message = "Reloading plug-in {PluginKey}.")]
    public static partial void Reloading(ILogger logger, string pluginKey);

    /// <summary>Logs that applying the plug-in states failed; the next heartbeat tries again.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">The error.</param>
    [LoggerMessage(EventId = 406, Level = LogLevel.Error, Message = "Applying the plug-in states failed; trying again with the next heartbeat.")]
    public static partial void ApplyFailed(ILogger logger, Exception exception);

    /// <summary>Logs that the change could not be sent to the other instances.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">The error.</param>
    [LoggerMessage(EventId = 407, Level = LogLevel.Warning, Message = "The plug-in change could not be sent to the other instances; they apply it with their next heartbeat.")]
    public static partial void PublishFailed(ILogger logger, Exception exception);
}
