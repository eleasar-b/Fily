using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Access;

/// <summary>A node with what it takes to work out access below it.</summary>
/// <param name="Path">The node and the folders above it, home folder first.</param>
/// <param name="Grants">The grants on the nodes of the path.</param>
/// <param name="AccessLevel">The person's access to the node.</param>
internal sealed record NodeAccess(IReadOnlyList<Node> Path, IReadOnlyList<Grant> Grants, AccessLevel AccessLevel)
{
    /// <summary>Gets the node.</summary>
    public Node Node => Path[^1];
}
