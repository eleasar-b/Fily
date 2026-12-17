namespace EByte.Fily.Contracts.Plugins;

/// <summary>The state of one plug-in on one pod.</summary>
/// <param name="PluginId">The plug-in's id.</param>
/// <param name="State">Whether the plug-in runs on that pod.</param>
/// <param name="Error">Why it failed, for <see cref="PluginRunState.Failed"/>.</param>
/// <param name="Generation">The generation of the administrator's last change that the pod has applied.</param>
/// <param name="LoadedSince">Since when the plug-in runs on that pod, for <see cref="PluginRunState.Loaded"/>.</param>
public sealed record PluginInstanceState(Guid PluginId, PluginRunState State, string? Error, long Generation, DateTimeOffset? LoadedSince = null);
