using EByte.Fily.Contracts.Roles;
using EByte.Splicer;

namespace EByte.Fily.Host.Roles;

/// <summary>A role, read from the <see cref="FilyRoleAttribute"/> of one or more contract interfaces.</summary>
/// <param name="Key">The role's key, such as <c>Fily.BlobStore</c>.</param>
/// <param name="Name">The role's name for people.</param>
/// <param name="Cardinality">How many plug-ins fill it at the same time.</param>
/// <param name="Description">What the role does, if its interfaces say.</param>
/// <param name="DefinedBy">The key of the plug-in whose contracts define the role, or <see langword="null"/> for Fily's own roles.</param>
/// <param name="Types">The interfaces that carry the role.</param>
internal sealed record RoleDefinition(
    string Key,
    string Name,
    RoleCardinality Cardinality,
    string? Description,
    string? DefinedBy,
    IReadOnlyList<TypeIdentity> Types)
{
    /// <summary>Gets a value indicating whether the role needs at least one plug-in.</summary>
    public bool NeedsProvider => Cardinality is RoleCardinality.ExactlyOne or RoleCardinality.AtLeastOne;

    /// <summary>Gets the configuration key that picks the plug-in of an <see cref="RoleCardinality.ExactlyOne"/> role.</summary>
    public string SettingKey => RoleSettings.Prefix + ":" + Key.Replace('.', ':');

    /// <summary>Gets the environment variable of <see cref="SettingKey"/>.</summary>
    public string EnvironmentVariable => SettingKey.Replace(":", "__", StringComparison.Ordinal);
}
