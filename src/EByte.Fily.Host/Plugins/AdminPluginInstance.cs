using EByte.Fily.Contracts.Plugins;

namespace EByte.Fily.Host.Plugins;

/// <summary>A plug-in's state on one instance.</summary>
/// <param name="Instance">The instance's name, in Kubernetes the pod's name.</param>
/// <param name="State">Whether the plug-in runs there.</param>
/// <param name="Error">Why it failed, for <see cref="PluginRunState.Failed"/>.</param>
/// <param name="Generation">The generation of the last change the instance has applied.</param>
/// <param name="LoadedSince">Since when the plug-in runs there, if it does.</param>
internal sealed record AdminPluginInstance(string Instance, PluginRunState State, string? Error, long Generation, DateTimeOffset? LoadedSince);
