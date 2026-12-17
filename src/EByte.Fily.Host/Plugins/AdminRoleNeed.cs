using EByte.Fily.Contracts.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Plugins;

/// <summary>A role a plug-in needs, as the plug-in details show it.</summary>
/// <param name="Key">The role's key.</param>
/// <param name="Name">The role's name.</param>
/// <param name="Cardinality">How many plug-ins fill it at the same time.</param>
/// <param name="Kind">Whether the plug-in cannot work without it, or uses it if it is there.</param>
/// <param name="ProvidedBy">The plug-ins that fill it now.</param>
internal sealed record AdminRoleNeed(string Key, string Name, RoleCardinality Cardinality, ServiceDependencyKind Kind, IReadOnlyList<PluginReference> ProvidedBy);
