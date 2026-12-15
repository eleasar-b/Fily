namespace EByte.Fily.Host.Plugins;

/// <summary>Another plug-in a plug-in on the plug-ins page relates to.</summary>
/// <param name="Key">The plug-in's programming key.</param>
/// <param name="Name">The plug-in's display name.</param>
internal sealed record PluginReference(string Key, string Name);
