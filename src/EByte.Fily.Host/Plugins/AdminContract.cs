namespace EByte.Fily.Host.Plugins;

/// <summary>A contract assembly, as the plug-in details show it.</summary>
/// <param name="Name">The assembly's name.</param>
/// <param name="Version">Its version: the one shipped, or the one the plug-in was built against.</param>
internal sealed record AdminContract(string Name, string Version);
