using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Access;

/// <summary>Where a node is, as far as a person may see: only folders they may read are named.</summary>
/// <param name="FolderId">The folder that holds the node, if the person may read it; else <see langword="null"/>.</param>
/// <param name="Location">The readable folders above the node, as in <c>Photos/2026</c>; empty at the top of a home folder or of what was shared.</param>
internal sealed record NodeLocation(Guid? FolderId, string Location)
{
    /// <summary>Builds a node's path from nodes loaded with <see cref="IMetadataStore.GetNodesWithAncestorsAsync"/>.</summary>
    /// <param name="nodesById">The node and the folders above it, among others.</param>
    /// <param name="nodeId">The node's id.</param>
    /// <returns>The node and the folders above it, home folder first; empty for an unknown node.</returns>
    public static List<Node> GetPath(IReadOnlyDictionary<Guid, Node> nodesById, Guid nodeId)
    {
        var path = new List<Node>();
        for (var node = nodesById.GetValueOrDefault(nodeId); node is not null; node = node.ParentId is { } parentId ? nodesById.GetValueOrDefault(parentId) : null)
        {
            path.Insert(0, node);
        }

        return path;
    }

    /// <summary>Works out where the last node of a path is for a person.</summary>
    /// <param name="path">The node and the folders above it, home folder first.</param>
    /// <param name="grants">The grants on the nodes of the path.</param>
    /// <param name="userAccount">The person.</param>
    /// <returns>The location.</returns>
    public static NodeLocation Of(IReadOnlyList<Node> path, IReadOnlyCollection<Grant> grants, UserAccount userAccount)
    {
        // Folders the person may not read stay unnamed, so a shared node does not reveal the owner's folders above it.
        var readable = new List<Node>();
        for (var i = 1; i < path.Count - 1; i++)
        {
            if (AccessResolver.Resolve([.. path.Take(i + 1)], grants, userAccount) >= AccessLevel.Read)
            {
                readable.Add(path[i]);
            }
        }

        var parent = path.Count >= 2 ? path[^2] : null;
        var parentReadable = parent is not null && (readable.Contains(parent) || (parent.ParentId is null && parent.OwnerId == userAccount.Id));
        return new NodeLocation(parentReadable ? parent!.Id : null, string.Join('/', readable.Select(n => n.Name)));
    }
}
