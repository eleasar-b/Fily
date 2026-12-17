using EByte.Splicer;

namespace EByte.Fily.Host.Roles;

/// <summary>A role a plug-in needs, read from its constructors.</summary>
/// <param name="RoleKey">The role's key.</param>
/// <param name="Kind">
/// <see cref="ServiceDependencyKind.Required"/> if the plug-in cannot work without it; otherwise it
/// uses the role if a plug-in fills it.
/// </param>
internal sealed record RoleNeed(string RoleKey, ServiceDependencyKind Kind);
