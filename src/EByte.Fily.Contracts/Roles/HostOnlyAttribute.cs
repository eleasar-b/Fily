namespace EByte.Fily.Contracts.Roles;

/// <summary>
/// Marks an interface of an infrastructure role that only the host may use, such as the store of every
/// plug-in's data: the plug-in that fills the role provides it, but Fily hands it to no other plug-in.
/// </summary>
[AttributeUsage(AttributeTargets.Interface, Inherited = false)]
public sealed class HostOnlyAttribute : Attribute
{
}
