using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Notifications;
using EByte.Fily.Contracts.Problems;

namespace EByte.Fily.Plugins.Files.Access;

/// <summary>Shows and changes who has access to a folder or file. Only people with manage access may.</summary>
public sealed class AccessService
{
    private const int MaxGroupNameLength = 255;

    private readonly FileService _fileService;
    private readonly IMetadataStore _metadataStore;
    private readonly IUserStore _userStore;
    private readonly INotifier _notifier;

    /// <summary>Creates the service.</summary>
    /// <param name="fileService">Finds nodes and checks access.</param>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="userStore">The store of the people who have signed in.</param>
    /// <param name="notifier">Tells people what was shared with them.</param>
    public AccessService(FileService fileService, IMetadataStore metadataStore, IUserStore userStore, INotifier notifier)
    {
        _fileService = fileService;
        _metadataStore = metadataStore;
        _userStore = userStore;
        _notifier = notifier;
    }

    /// <summary>Returns who has access to a node.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="userAccount">The person; they need manage access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The owner and every grant that applies to the node.</returns>
    public async Task<AccessList> GetAccessListAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var nodeAccess = await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Manage, cancellationToken);
        var path = nodeAccess.Path;
        var grants = await _metadataStore.GetGrantsAsync([.. path.Select(n => n.Id)], cancellationToken);

        // For each person or group, the grant closest to the node.
        var closest = new Dictionary<(PrincipalKind, string), (Grant Grant, Node Node)>();
        for (var i = path.Count - 1; i >= 0; i--)
        {
            foreach (var grant in grants.Where(g => g.NodeId == path[i].Id))
            {
                closest.TryAdd((grant.PrincipalKind, grant.PrincipalId), (grant, path[i]));
            }
        }

        var ownerId = nodeAccess.Node.OwnerId;
        var userIds = closest.Keys.Where(k => k.Item1 == PrincipalKind.User).Select(k => Guid.Parse(k.Item2)).Append(ownerId).ToHashSet();
        var userAccounts = (await _userStore.GetUsersAsync(userIds, cancellationToken)).ToDictionary(u => u.Id);
        var owner = userAccounts.GetValueOrDefault(ownerId);
        var entries = closest.Values.Select(c =>
        {
            var inherited = c.Node.Id != nodeId;
            var grantee = c.Grant.PrincipalKind == PrincipalKind.User ? userAccounts.GetValueOrDefault(Guid.Parse(c.Grant.PrincipalId)) : null;
            return new AccessEntry(
                c.Grant.PrincipalKind,
                c.Grant.PrincipalId,
                grantee?.Name ?? c.Grant.PrincipalId,
                grantee?.Email,
                c.Grant.AccessLevel,
                inherited ? c.Node.Id : null,
                inherited ? c.Node.Name : null);
        });
        return new AccessList(
            nodeId,
            new AccessEntry(PrincipalKind.User, ownerId.ToString(), owner?.Name ?? "Unknown", owner?.Email, AccessLevel.Manage, null, null),
            [.. entries.OrderBy(e => e.PrincipalKind).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)]);
    }

    /// <summary>Gives a person or group access to a node, or changes the access their grant on it gives.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="setGrantRequest">Whom to give which access.</param>
    /// <param name="userAccount">The person; they need manage access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Who has access now.</returns>
    /// <exception cref="ProblemException">The person or group or the level is not valid.</exception>
    public async Task<AccessList> SetGrantAsync(Guid nodeId, SetGrantRequest setGrantRequest, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var nodeAccess = await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Manage, cancellationToken);
        if (setGrantRequest.AccessLevel is <= AccessLevel.None or > AccessLevel.Manage)
        {
            throw new ProblemException(new FieldProblem("accessLevel", FilyProblems.InvalidValue));
        }

        var principalId = await ValidatePrincipalAsync(setGrantRequest, nodeAccess.Node.OwnerId, cancellationToken);
        var previousGrants = await _metadataStore.GetGrantsAsync([nodeId], cancellationToken);
        await _metadataStore.SetGrantAsync(new Grant(nodeId, setGrantRequest.PrincipalKind, principalId, setGrantRequest.AccessLevel), cancellationToken);
        // Changing the access of somebody who has the node already is no news to them.
        if (!previousGrants.Any(g => g.PrincipalKind == setGrantRequest.PrincipalKind && g.PrincipalId == principalId))
        {
            await _notifier.NotifyAsync(setGrantRequest.PrincipalKind, principalId, userAccount.Id, SharedNotification(nodeAccess.Node, setGrantRequest.PrincipalKind, principalId, userAccount));
        }

        return await GetAccessListAsync(nodeId, userAccount, cancellationToken);
    }

    /// <summary>Removes a person's or group's grant on a node; grants on folders above it stay.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="principalKind">Whether <paramref name="principalId"/> is a person or a group.</param>
    /// <param name="principalId">The person's account id or the group's name.</param>
    /// <param name="userAccount">The person; they need manage access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Who has access now.</returns>
    public async Task<AccessList> RemoveGrantAsync(Guid nodeId, PrincipalKind principalKind, string principalId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Manage, cancellationToken);
        // Grants store account ids in one spelling (see SetGrantAsync); match any spelling of the same id.
        if (principalKind == PrincipalKind.User && Guid.TryParse(principalId, out var userId))
        {
            principalId = userId.ToString();
        }

        await _metadataStore.RemoveGrantAsync(nodeId, principalKind, principalId, cancellationToken);
        return await GetAccessListAsync(nodeId, userAccount, cancellationToken);
    }

    private static Notification SharedNotification(Node node, PrincipalKind principalKind, string principalId, UserAccount userAccount)
    {
        // A file has no page of its own.
        var link = node.Kind == NodeKind.Folder ? $"/files/{node.Id}" : "/shared";
        var key = $"files.node:{node.Id}";
        var actor = new ProblemParameter("actor", userAccount.Name);
        var name = new ProblemParameter("name", node.Name);
        return principalKind == PrincipalKind.User
            ? new Notification("files.shared-with-you", $"{userAccount.Name} shared “{node.Name}” with you", link, key) { Parameters = [actor, name] }
            : new Notification("files.shared-with-group", $"{userAccount.Name} shared “{node.Name}” with the group {principalId}", link, key)
            {
                Parameters = [actor, name, new ProblemParameter("group", principalId)],
            };
    }

    private async Task<string> ValidatePrincipalAsync(SetGrantRequest setGrantRequest, Guid ownerId, CancellationToken cancellationToken)
    {
        if (setGrantRequest.PrincipalKind == PrincipalKind.Group)
        {
            var groupName = setGrantRequest.PrincipalId?.Trim();
            return string.IsNullOrEmpty(groupName) || groupName.Length > MaxGroupNameLength
                ? throw new ProblemException(new FieldProblem("principalId", FilesProblems.GroupNameLength, new ProblemParameter("max", MaxGroupNameLength)))
                : groupName;
        }

        if (setGrantRequest.PrincipalKind != PrincipalKind.User
            || !Guid.TryParse(setGrantRequest.PrincipalId, out var userId)
            || await _userStore.GetUserAsync(userId, cancellationToken) is null)
        {
            throw new ProblemException(new FieldProblem("principalId", FilesProblems.UnknownPerson));
        }

        return userId == ownerId
            ? throw new ProblemException(new FieldProblem("principalId", FilesProblems.OwnerAccess))
            : userId.ToString();
    }
}
