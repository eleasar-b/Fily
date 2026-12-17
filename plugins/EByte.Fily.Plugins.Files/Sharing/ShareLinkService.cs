using System.Buffers.Text;
using System.Security.Cryptography;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Plugins.Files.Access;
using Microsoft.AspNetCore.Identity;

namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>Shows, creates, changes and removes the share links of folders and files. Only people with share access may.</summary>
public sealed class ShareLinkService
{
    private const int TokenBytes = 16;
    private const int MaxPasswordLength = 256;

    private readonly FileService _fileService;
    private readonly IFilyStores _filyStores;
    private readonly ShareLinkStore _shareLinkStore;
    private readonly TimeProvider _timeProvider;
    private readonly PasswordHasher<ShareLink> _passwordHasher = new();

    /// <summary>Creates the service.</summary>
    /// <param name="fileService">Finds nodes and checks access.</param>
    /// <param name="filyStores">The stores.</param>
    /// <param name="shareLinkStore">The share links.</param>
    /// <param name="timeProvider">The clock for creation and expiry times.</param>
    public ShareLinkService(FileService fileService, IFilyStores filyStores, ShareLinkStore shareLinkStore, TimeProvider timeProvider)
    {
        _fileService = fileService;
        _filyStores = filyStores;
        _shareLinkStore = shareLinkStore;
        _timeProvider = timeProvider;
    }

    /// <summary>Returns a node's share link.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="userAccount">The person; they need share access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The link, or <see langword="null"/> if the node has none.</returns>
    public async Task<ShareLinkItem?> GetAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Share, cancellationToken);
        var shareLinks = await _shareLinkStore.GetByNodesAsync([nodeId], cancellationToken);
        return shareLinks.Count == 0 ? null : ShareLinkItem.From(shareLinks[0]);
    }

    /// <summary>
    /// Returns the share links the person created that still work for them: links on nodes in the trash or
    /// that the person may no longer share are left out, as visitors cannot open them either.
    /// </summary>
    /// <param name="userAccount">The person.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The links, newest first. Expired links are included so they can be renewed or removed.</returns>
    public async Task<IReadOnlyList<ShareLinkOverviewItem>> GetMineAsync(UserAccount userAccount, CancellationToken cancellationToken)
    {
        var metadata = _filyStores.Metadata;
        var shareLinks = await _shareLinkStore.GetCreatedByAsync(userAccount.Id, cancellationToken);
        var nodesById = (await metadata.GetNodesWithAncestorsAsync([.. shareLinks.Select(s => s.NodeId)], cancellationToken)).ToDictionary(n => n.Id);
        var grants = await metadata.GetGrantsAsync(nodesById.Keys, cancellationToken);
        var shareLinkOverviewItems = new List<ShareLinkOverviewItem>();
        foreach (var shareLink in shareLinks.OrderByDescending(s => s.Created))
        {
            var path = NodeLocation.GetPath(nodesById, shareLink.NodeId);
            if (path.Count == 0)
            {
                // The node is gone for good, so its link can never work again.
                await _shareLinkStore.RemoveByTokenAsync(shareLink.Token, cancellationToken);
                continue;
            }

            if (AccessResolver.Resolve(path, grants, userAccount) >= AccessLevel.Share)
            {
                var node = path[^1];
                var nodeLocation = NodeLocation.Of(path, grants, userAccount);
                var shareLinkItem = ShareLinkItem.From(shareLink);
                shareLinkOverviewItems.Add(new ShareLinkOverviewItem(
                    node.Id, node.Kind, node.Name, node.OwnerId, nodeLocation.FolderId, nodeLocation.Location,
                    shareLinkItem.Path, shareLinkItem.Created, shareLinkItem.Expires, shareLinkItem.HasPassword));
            }
        }

        return shareLinkOverviewItems;
    }

    /// <summary>Creates a node's share link, or changes the expiry and password of the one it has; its URL stays.</summary>
    /// <param name="nodeId">The node's id; not a home folder.</param>
    /// <param name="setShareLinkRequest">The link's settings.</param>
    /// <param name="userAccount">The person; they need share access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The link.</returns>
    /// <exception cref="ArgumentException">The settings are not valid.</exception>
    public async Task<ShareLinkItem> SetAsync(Guid nodeId, SetShareLinkRequest setShareLinkRequest, UserAccount userAccount, CancellationToken cancellationToken)
    {
        var nodeAccess = await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Share, cancellationToken);
        if (nodeAccess.Node.ParentId is null)
        {
            throw new ArgumentException("A home folder cannot be shared by link; share a folder in it.", nameof(nodeId));
        }

        var now = _timeProvider.GetUtcNow();
        if (setShareLinkRequest.Expires <= now)
        {
            throw new ArgumentException("The expiry date must be in the future.", nameof(setShareLinkRequest));
        }

        var existing = await _shareLinkStore.GetByNodesAsync([nodeId], cancellationToken);
        var shareLink = existing.Count > 0 ? existing[0] : new ShareLink(nodeId, CreateToken(), userAccount.Id, now, null, null);
        shareLink = shareLink with
        {
            Expires = setShareLinkRequest.Expires,
            PasswordHash = HashPassword(setShareLinkRequest, shareLink),
        };
        return ShareLinkItem.From(await _shareLinkStore.SetAsync(shareLink, cancellationToken));
    }

    /// <summary>Removes a node's share link; the link stops working at once.</summary>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="userAccount">The person; they need share access.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the link is removed.</returns>
    public async Task RemoveAsync(Guid nodeId, UserAccount userAccount, CancellationToken cancellationToken)
    {
        await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Share, cancellationToken);
        await _shareLinkStore.RemoveAsync(nodeId, cancellationToken);
    }

    private static string CreateToken()
    {
        // 128 random bits: nobody can guess a link, so a link without a password is safe to send.
        return Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
    }

    private string? HashPassword(SetShareLinkRequest setShareLinkRequest, ShareLink shareLink)
    {
        if (!setShareLinkRequest.PasswordRequired)
        {
            return null;
        }

        if (setShareLinkRequest.Password is null)
        {
            return shareLink.PasswordHash ?? throw new ArgumentException("Enter a password.", nameof(setShareLinkRequest));
        }

        return setShareLinkRequest.Password.Length is 0 or > MaxPasswordLength
            ? throw new ArgumentException($"A password must have 1 to {MaxPasswordLength} characters.", nameof(setShareLinkRequest))
            : _passwordHasher.HashPassword(shareLink, setShareLinkRequest.Password);
    }
}
