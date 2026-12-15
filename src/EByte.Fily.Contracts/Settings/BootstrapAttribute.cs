namespace EByte.Fily.Contracts.Settings;

/// <summary>
/// Marks a setting that only the deployment may set (environment variables, Helm values, command
/// line), never the settings page. Use it for everything Fily needs before the page works, and for
/// every value that could lock the installation out when wrong, such as a connection or its credentials.
/// The page still shows it, read-only, with the environment variable that sets it.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class BootstrapAttribute : Attribute
{
}
