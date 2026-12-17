namespace EByte.Fily.Contracts.Roles;

/// <summary>
/// Makes a contract interface a role: a job plug-ins fill. A plug-in provides the role if one of its
/// classes implements the interface, and needs it if one of its constructors takes the interface
/// (<c>T</c> needs it, <c>T?</c> and <c>IEnumerable&lt;T&gt;</c> use it if it is there). Fily reads both
/// from the plug-in's files before it loads it, checks that every needed role has a plug-in, and shows
/// the roles on the plug-ins page. Plug-ins may define roles of their own in their contracts.
/// </summary>
/// <remarks>
/// Take role services only through the constructor, never from an <see cref="IServiceProvider"/>:
/// otherwise Fily cannot see that the plug-in needs them. Several interfaces may share one key, when
/// the same plug-in always provides them together.
/// </remarks>
/// <param name="key">
/// The role's key, unique across all plug-ins and prefixed like a plug-in key, such as
/// <c>Fily.BlobStore</c> or <c>Acme.DocumentServer</c>.
/// </param>
/// <param name="name">The role's name for people, such as <c>Blob store</c>.</param>
/// <param name="cardinality">How many plug-ins fill the role at the same time.</param>
[AttributeUsage(AttributeTargets.Interface, Inherited = false)]
public sealed class FilyRoleAttribute(string key, string name, RoleCardinality cardinality) : Attribute
{
    /// <summary>Gets the role's key, such as <c>Fily.BlobStore</c>.</summary>
    public string Key { get; } = key;

    /// <summary>Gets the role's name for people, such as <c>Blob store</c>.</summary>
    public string Name { get; } = name;

    /// <summary>Gets how many plug-ins fill the role at the same time.</summary>
    public RoleCardinality Cardinality { get; } = cardinality;

    /// <summary>Gets or sets one sentence on what the role does, shown on the plug-ins page.</summary>
    public string? Description { get; set; }
}
