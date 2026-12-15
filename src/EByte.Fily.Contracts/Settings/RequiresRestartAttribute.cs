namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// Marks a setting the plug-in reads only when it starts, such as while it registers its services.
/// When it changes, Fily reloads the plug-in on every pod. Only feature plug-ins may use it: in an
/// infrastructure plug-in, which is never reloaded, such a setting counts as <see cref="BootstrapAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class RequiresRestartAttribute : Attribute
{
}
