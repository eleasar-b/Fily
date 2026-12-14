namespace EByte.Fily.Host.Hosting;

/// <summary>Log messages of the host's start-up.</summary>
internal static partial class HostingLog
{
    /// <summary>Logs that the plug-in folder is missing.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="pluginDirectory">The folder that was looked for.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Plug-in folder {PluginDirectory} does not exist; starting without plug-ins.")]
    public static partial void PluginDirectoryMissing(ILogger logger, string pluginDirectory);

    /// <summary>Logs how many plug-ins were loaded.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="infrastructurePluginCount">The number of infrastructure plug-ins loaded.</param>
    /// <param name="featurePluginCount">The number of other plug-ins loaded.</param>
    /// <param name="pluginDirectory">The folder they were loaded from.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Loaded {InfrastructurePluginCount} infrastructure and {FeaturePluginCount} other plug-ins from {PluginDirectory}.")]
    public static partial void PluginsLoaded(ILogger logger, int infrastructurePluginCount, int featurePluginCount, string pluginDirectory);
}
