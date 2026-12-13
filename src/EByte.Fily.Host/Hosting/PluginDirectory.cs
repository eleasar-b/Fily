namespace EByte.Fily.Host.Hosting;

/// <summary>Finds the folder that holds one sub-folder per plug-in.</summary>
internal static class PluginDirectory
{
    /// <summary>The configuration key of the plug-in folder.</summary>
    public const string ConfigurationKey = "Fily:PluginDirectory";

    /// <summary>
    /// Returns the configured plug-in folder as a full path. A relative path is relative to the
    /// content root; without a setting the folder is <c>plugins</c> below the content root.
    /// </summary>
    /// <param name="configuration">The application's configuration.</param>
    /// <param name="hostEnvironment">The host environment that supplies the content root.</param>
    /// <returns>The full path of the plug-in folder; it may not exist.</returns>
    public static string Resolve(IConfiguration configuration, IHostEnvironment hostEnvironment)
    {
        var configuredPath = configuration[ConfigurationKey];
        return Path.GetFullPath(string.IsNullOrWhiteSpace(configuredPath) ? "plugins" : configuredPath, hostEnvironment.ContentRootPath);
    }
}
