using EByte.Fily.Contracts;
using EByte.Splicer;

namespace EByte.Fily.Host.Hosting;

/// <summary>Start-up helpers for the host's <see cref="PluginHost"/>.</summary>
internal static class PluginHostExtensions
{
    /// <summary>
    /// Loads the plug-ins below <paramref name="pluginDirectory"/> in two phases: first the
    /// <see cref="PluginStage.Infrastructure"/> plug-ins, then <paramref name="afterInfrastructure"/>
    /// runs, then <paramref name="loadFeatures"/> loads every other plug-in. A missing folder is not an
    /// error: the host then loads no plug-ins, logs a warning and still runs <paramref name="afterInfrastructure"/>.
    /// </summary>
    /// <param name="pluginHost">The plug-in host.</param>
    /// <param name="pluginDirectory">The folder that holds one sub-folder per plug-in.</param>
    /// <param name="logger">The logger for start-up messages.</param>
    /// <param name="afterInfrastructure">Runs between the phases, such as the check that every required service is there.</param>
    /// <param name="isSwitchedOff">Whether the deployment switches a plug-in off; such an infrastructure plug-in is not loaded.</param>
    /// <param name="loadFeatures">Loads the other plug-ins and returns how many it loaded.</param>
    public static void LoadPluginsFrom(this PluginHost pluginHost, string pluginDirectory, ILogger logger, Action afterInfrastructure, Func<string, bool> isSwitchedOff, Func<int> loadFeatures)
    {
        if (!Directory.Exists(pluginDirectory))
        {
            HostingLog.PluginDirectoryMissing(logger, pluginDirectory);
            afterInfrastructure();
            return;
        }

        var infrastructurePlugins = pluginHost.LoadAll(pluginDirectory, p => IsInfrastructure(p) && !isSwitchedOff(p.Key));
        afterInfrastructure();

        var featurePluginCount = loadFeatures();
        HostingLog.PluginsLoaded(logger, infrastructurePlugins.Count, featurePluginCount, pluginDirectory);
    }

    /// <summary>
    /// Runs every <see cref="IInfrastructureInitializer"/> the loaded plug-ins register, one after
    /// another, and waits for each.
    /// </summary>
    /// <param name="pluginHost">The plug-in host, with the infrastructure plug-ins loaded.</param>
    public static void RunInfrastructureInitializers(this PluginHost pluginHost)
    {
        foreach (var infrastructureInitializer in pluginHost.GetServices<IInfrastructureInitializer>())
        {
            infrastructureInitializer.InitializeAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    /// <summary>Returns whether a plug-in declares itself an infrastructure plug-in.</summary>
    /// <param name="pluginDescriptor">The plug-in, read but not loaded.</param>
    /// <returns><see langword="true"/> for <see cref="PluginStage.Infrastructure"/>.</returns>
    public static bool IsInfrastructure(PluginDescriptor pluginDescriptor)
    {
        var filyPluginAttribute = pluginDescriptor.AssemblyAttributes.FirstOrDefault(a => a.TypeName == typeof(FilyPluginAttribute).FullName);
        // Splicer decodes enum arguments as their underlying number.
        return filyPluginAttribute is not null
            && filyPluginAttribute.NamedArguments.TryGetValue(nameof(FilyPluginAttribute.Stage), out var stage)
            && stage is int stageNumber
            && (PluginStage)stageNumber == PluginStage.Infrastructure;
    }
}
