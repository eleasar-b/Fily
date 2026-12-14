namespace EByte.Fily.Contracts;

/// <summary>When Fily loads a plug-in, and whether it may ever be unloaded.</summary>
public enum PluginStage
{
    /// <summary>
    /// The default: loaded after the infrastructure and the stored settings, so the plug-in sees every
    /// setting while it registers its services. It can be unloaded and reloaded while Fily runs, for
    /// example when one of its settings changes, and must stay correct when that happens.
    /// </summary>
    Feature = 0,

    /// <summary>
    /// Loaded first and never unloaded while Fily runs; a new version needs a restart. For plug-ins that
    /// provide what everything else builds on: the database (metadata and user stores, leases, Data
    /// Protection keys), the blob store or the event bus. Such a plug-in reads only settings from the
    /// deployment (environment variables, files), because the database is not ready when it loads.
    /// </summary>
    Infrastructure = 1,
}
