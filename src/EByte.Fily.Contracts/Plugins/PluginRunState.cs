namespace EByte.Fily.Contracts.Plugins;

/// <summary>Whether a plug-in runs on a pod.</summary>
public enum PluginRunState
{
    /// <summary>The plug-in is loaded and running.</summary>
    Loaded = 0,

    /// <summary>The plug-in is not loaded.</summary>
    Unloaded = 1,

    /// <summary>The plug-in should run but could not be loaded; see the error.</summary>
    Failed = 2,

    /// <summary>The plug-in was unloaded, but something still holds its memory; restarting the pod frees it.</summary>
    Leaked = 3,
}
