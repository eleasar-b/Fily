using EByte.Fily.Contracts;

namespace EByte.Fily.Host.Plugins;

/// <summary>An installed plug-in as the plug-ins page shows it.</summary>
/// <param name="Id">The plug-in's id, which stays the same across versions.</param>
/// <param name="Key">The plug-in's programming key, such as <c>EByte.Fily.Files</c>.</param>
/// <param name="Name">The plug-in's display name.</param>
/// <param name="Version">The plug-in's version, if it has one.</param>
/// <param name="Authors">Who made the plug-in, if it says.</param>
/// <param name="Description">What the plug-in does, if it says.</param>
/// <param name="Stage">Whether the plug-in is infrastructure, which is always loaded, or a feature.</param>
/// <param name="Loaded">Whether the plug-in should be loaded on every instance.</param>
/// <param name="Generation">Grows with every change an administrator makes; an instance whose generation is lower has not applied the last change yet.</param>
/// <param name="LockedBy">The environment variable that switches the plug-in off, if the deployment does.</param>
/// <param name="UnloadBlockedReason">Why the plug-in cannot be unloaded, such as being the only sign-in plug-in.</param>
/// <param name="Dependents">The loaded plug-ins that need this one and are unloaded with it.</param>
/// <param name="BlockedBy">The switched-off plug-ins this one needs, so it cannot load until they do.</param>
/// <param name="SettingsSection">The plug-in's first section on the settings page, if it has one.</param>
/// <param name="Instances">The plug-in's state on every instance that has reported lately.</param>
/// <param name="InactiveReason">Why the plug-in stays switched off because other plug-ins fill its roles, naming the setting.</param>
/// <param name="Provides">The roles the plug-in provides.</param>
/// <param name="Needs">The roles the plug-in needs or uses.</param>
/// <param name="Technical">The technical details, read from the plug-in's folder.</param>
internal sealed record AdminPlugin(
    Guid Id,
    string Key,
    string Name,
    string? Version,
    string? Authors,
    string? Description,
    PluginStage Stage,
    bool Loaded,
    long Generation,
    string? LockedBy,
    string? UnloadBlockedReason,
    IReadOnlyList<PluginDependent> Dependents,
    IReadOnlyList<PluginReference> BlockedBy,
    string? SettingsSection,
    IReadOnlyList<AdminPluginInstance> Instances,
    string? InactiveReason,
    IReadOnlyList<AdminRoleReference> Provides,
    IReadOnlyList<AdminRoleNeed> Needs,
    AdminPluginTechnical Technical);
