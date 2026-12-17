namespace EByte.Fily.Host.Plugins;

/// <summary>A plug-in that can fill a role.</summary>
/// <param name="Key">The plug-in's key.</param>
/// <param name="Name">The plug-in's name.</param>
/// <param name="Active">Whether it fills the role now.</param>
/// <param name="Note">Why it fills the role or not, such as the setting that picked another plug-in.</param>
internal sealed record AdminRoleProvider(string Key, string Name, bool Active, string? Note);
