using EByte.Splicer;

namespace EByte.Fily.Host.Hosting;

/// <summary>Start-up helpers for the host's <see cref="PluginHost"/>.</summary>
internal static class PluginHostExtensions
{
    /// <summary>
    /// Loads every plug-in below <paramref name="pluginDirectory"/>. A missing folder is not an error:
    /// the host then starts without plug-ins and logs a warning.
    /// </summary>
    /// <param name="pluginHost">The plug-in host.</param>
    /// <param name="pluginDirectory">The folder that holds one sub-folder per plug-in.</param>
    /// <param name="logger">The logger for start-up messages.</param>
    public static void LoadPluginsFrom(this PluginHost pluginHost, string pluginDirectory, ILogger logger)
    {
        if (!Directory.Exists(pluginDirectory))
        {
            HostingLog.PluginDirectoryMissing(logger, pluginDirectory);
            return;
        }

        var pluginDescriptors = pluginHost.LoadAll(pluginDirectory);
        HostingLog.PluginsLoaded(logger, pluginDescriptors.Count, pluginDirectory);
    }
}
