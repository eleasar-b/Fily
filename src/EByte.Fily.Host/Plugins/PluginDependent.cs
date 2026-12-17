namespace EByte.Fily.Host.Plugins;

/// <summary>A loaded plug-in that is unloaded together with another one, because it needs it.</summary>
/// <param name="Key">The plug-in's key.</param>
/// <param name="Name">The plug-in's name.</param>
/// <param name="Parent">The key of the plug-in it needs, which is unloaded too: the one asked for or another dependent.</param>
/// <param name="Role">The name of the role it needs from <paramref name="Parent"/>, if it needs one; otherwise it uses its contracts.</param>
internal sealed record PluginDependent(string Key, string Name, string Parent, string? Role);
