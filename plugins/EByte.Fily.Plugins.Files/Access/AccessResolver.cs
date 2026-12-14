using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;

namespace EByte.Fily.Plugins.Files.Access;

/// <summary>Works out what a person may do with a node from the grants on it and the folders above it.</summary>
internal static class AccessResolver
{
    /// <summary>
    /// Returns a person's access to the last node of <paramref name="path"/>. Nobody has access to a node
    /// in the trash or below a folder in the trash. The owner may do everything else. Otherwise, for the person and each of their groups the grant closest to the node
    /// counts, and the highest of those wins.
    /// </summary>
    /// <param name="path">The node and the folders above it, home folder first.</param>
    /// <param name="grants">The grants on the nodes of the path; others are ignored.</param>
    /// <param name="userAccount">The person.</param>
    /// <returns>The person's access.</returns>
    public static AccessLevel Resolve(IReadOnlyList<Node> path, IReadOnlyCollection<Grant> grants, UserAccount userAccount)
    {
        if (path.Count == 0 || path.Any(n => n.Trashed is not null))
        {
            return AccessLevel.None;
        }

        if (path[^1].OwnerId == userAccount.Id)
        {
            return AccessLevel.Manage;
        }

        var userId = userAccount.Id.ToString();
        var decided = new HashSet<(PrincipalKind, string)>();
        var accessLevel = AccessLevel.None;
        for (var i = path.Count - 1; i >= 0; i--)
        {
            foreach (var grant in grants.Where(g => g.NodeId == path[i].Id && Applies(g, userId, userAccount.Groups)))
            {
                if (decided.Add((grant.PrincipalKind, grant.PrincipalId)) && grant.AccessLevel > accessLevel)
                {
                    accessLevel = grant.AccessLevel;
                }
            }
        }

        return accessLevel;
    }

    private static bool Applies(Grant grant, string userId, IReadOnlyList<string> groups)
    {
        return grant.PrincipalKind == PrincipalKind.User
            ? grant.PrincipalId == userId
            : groups.Contains(grant.PrincipalId, StringComparer.Ordinal);
    }
}
