namespace EByte.Fily.Contracts.Roles;

/// <summary>
/// Marks an interface of a role that the host itself provides to plug-ins, built on another interface
/// of the role, such as each plug-in's own data store: no plug-in implements it, and plug-ins that take
/// it in their constructors need the role.
/// </summary>
[AttributeUsage(AttributeTargets.Interface, Inherited = false)]
public sealed class ProvidedByHostAttribute : Attribute
{
}
