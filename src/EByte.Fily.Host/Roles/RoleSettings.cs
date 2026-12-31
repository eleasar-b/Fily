namespace EByte.Fily.Host.Roles;

/// <summary>The configuration of roles.</summary>
internal static class RoleSettings
{
    /// <summary>
    /// The configuration section whose keys pick the plug-in of a role that exactly one plug-in fills,
    /// such as <c>Fily:Roles:Fily:BlobStore</c> = <c>EByte.Fily.BlobStore.S3</c>; the role key's dots become colons.
    /// </summary>
    public const string Prefix = "Fily:Roles";
}
