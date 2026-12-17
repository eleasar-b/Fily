using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Host.Plugins;

/// <summary>A role a plug-in provides, as the plug-in details show it.</summary>
/// <param name="Key">The role's key.</param>
/// <param name="Name">The role's name.</param>
/// <param name="Cardinality">How many plug-ins fill it at the same time.</param>
internal sealed record AdminRoleReference(string Key, string Name, RoleCardinality Cardinality);
