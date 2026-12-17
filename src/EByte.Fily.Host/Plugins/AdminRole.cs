using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Host.Plugins;

/// <summary>A role as the roles view of the plug-ins page shows it.</summary>
/// <param name="Key">The role's key, such as <c>Fily.BlobStore</c>.</param>
/// <param name="Name">The role's name.</param>
/// <param name="Cardinality">How many plug-ins fill it at the same time.</param>
/// <param name="Description">What the role does, if it says.</param>
/// <param name="DefinedBy">The plug-in that defines the role, or <see langword="null"/> for Fily's own.</param>
/// <param name="ProvidedBy">The installed plug-ins that can fill it.</param>
/// <param name="NeededBy">The installed plug-ins that take it in their constructors.</param>
/// <param name="Missing">Whether a plug-in needs the role, or Fily does, and no running plug-in fills it.</param>
internal sealed record AdminRole(
    string Key,
    string Name,
    RoleCardinality Cardinality,
    string? Description,
    PluginReference? DefinedBy,
    IReadOnlyList<AdminRoleProvider> ProvidedBy,
    IReadOnlyList<AdminRoleNeeder> NeededBy,
    bool Missing);
