namespace EByte.Fily.Contracts.Plugins;

/// <summary>Whether an administrator wants a feature plug-in loaded.</summary>
/// <param name="PluginId">The plug-in's id.</param>
/// <param name="Loaded">Whether the plug-in should be loaded.</param>
/// <param name="Generation">Grows by one with every change; a pod reloads a loaded plug-in when the generation it applied is older and the change asked for a reload.</param>
/// <param name="ReloadGeneration">The generation of the last change that asked for a reload.</param>
/// <param name="ChangedBy">Who made the last change.</param>
/// <param name="ChangedAt">When the last change was made.</param>
public sealed record PluginDesiredState(Guid PluginId, bool Loaded, long Generation, long ReloadGeneration, string ChangedBy, DateTimeOffset ChangedAt);
