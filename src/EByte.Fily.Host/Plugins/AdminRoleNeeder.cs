using EByte.Splicer;

namespace EByte.Fily.Host.Plugins;

/// <summary>A plug-in that needs a role.</summary>
/// <param name="Key">The plug-in's key.</param>
/// <param name="Name">The plug-in's name.</param>
/// <param name="Kind">Whether it cannot work without the role, or uses it if it is there.</param>
internal sealed record AdminRoleNeeder(string Key, string Name, ServiceDependencyKind Kind);
