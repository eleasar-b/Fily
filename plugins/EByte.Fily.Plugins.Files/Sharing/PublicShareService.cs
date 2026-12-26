using System.Security.Cryptography;
using System.Threading.RateLimiting;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Plugins.Files.Access;
using EByte.Fily.Plugins.Files.Previews;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>
/// Opens share links for anyone who has one, without sign-in. A link works while it has not expired and
/// its creator may still share the node; otherwise it does not exist (<see cref="NodeNotFoundException"/>).
/// A link with a password opens with an unlock ticket, which the visitor gets for the right password.
/// </summary>
public sealed class PublicShareService : IDisposable
{
    private const string NotFoundMessage = "This link does not exist or has expired.";
    private static readonly TimeSpan _unlockLifetime = TimeSpan.FromHours(12);

    private readonly IMetadataStore _metadataStore;
    private readonly IUserStore _userStore;
    private readonly IBlobStore _blobStore;
    private readonly ShareLinkStore _shareLinkStore;
    private readonly TimeProvider _timeProvider;
    private readonly ITimeLimitedDataProtector _timeLimitedDataProtector;
    private readonly ThumbnailService _thumbnailService;
    private readonly PasswordHasher<ShareLink> _passwordHasher = new();

    // shortcut: counted per pod, so n pods allow n times the attempts; move to the cache plug-in (Valkey) once there is one.
    private readonly PartitionedRateLimiter<string> _unlockRateLimiter = PartitionedRateLimiter.Create<string, string>(token =>
        RateLimitPartition.GetFixedWindowLimiter(token, _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5) }));

    /// <summary>Creates the service.</summary>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="userStore">The store of the people who have signed in.</param>
    /// <param name="blobStore">The blob store.</param>
    /// <param name="shareLinkStore">The share links.</param>
    /// <param name="timeProvider">The clock for expiry times.</param>
    /// <param name="dataProtectionProvider">Protects unlock tickets with the keys all pods share.</param>
    /// <param name="thumbnailService">Tells which files have thumbnails.</param>
    public PublicShareService(IMetadataStore metadataStore, IUserStore userStore, IBlobStore blobStore, ShareLinkStore shareLinkStore, TimeProvider timeProvider, IDataProtectionProvider dataProtectionProvider, ThumbnailService thumbnailService)
    {
        _metadataStore = metadataStore;
        _userStore = userStore;
        _blobStore = blobStore;
        _shareLinkStore = shareLinkStore;
        _thumbnailService = thumbnailService;
        _timeProvider = timeProvider;
        _timeLimitedDataProtector = dataProtectionProvider.CreateProtector("EByte.Fily.Plugins.Files.ShareLinkUnlock").ToTimeLimitedDataProtector();
    }

    /// <summary>Returns what a link's visitors see before they open it.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="unlockTicket">The visitor's unlock ticket, if they have one.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The shared node and whether the visitor must enter the password first.</returns>
    /// <exception cref="NodeNotFoundException">The link does not work.</exception>
    public async Task<PublicShare> GetShareAsync(string token, string? unlockTicket, CancellationToken cancellationToken)
    {
        var (shareLink, path, creator) = await ResolveAsync(token, cancellationToken);
        return new PublicShare(PublicNode.From(path[^1]) with { HasThumbnail = _thumbnailService.CreateCheck().HasThumbnail(path[^1]) }, creator.Name, shareLink.Expires, !IsUnlocked(shareLink, unlockTicket));
    }

    /// <summary>Checks a link's password and returns an unlock ticket for it.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="password">The password the visitor entered.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The ticket, valid for some hours and until the password changes.</returns>
    /// <exception cref="NodeNotFoundException">The link does not work.</exception>
    /// <exception cref="TooManyAttemptsException">The link got too many attempts lately.</exception>
    /// <exception cref="ShareLinkLockedException">The password is wrong.</exception>
    public async Task<string> UnlockAsync(string token, string password, CancellationToken cancellationToken)
    {
        var (shareLink, _, _) = await ResolveAsync(token, cancellationToken);
        if (shareLink.PasswordHash is null)
        {
            return CreateTicket(shareLink);
        }

        using var rateLimitLease = _unlockRateLimiter.AttemptAcquire(token);
        if (!rateLimitLease.IsAcquired)
        {
            throw new TooManyAttemptsException("Too many attempts. Wait a few minutes and try again.");
        }

        if (_passwordHasher.VerifyHashedPassword(shareLink, shareLink.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            throw new ShareLinkLockedException("The password is wrong.");
        }

        return CreateTicket(shareLink);
    }

    /// <summary>Returns a folder inside a link with its contents.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="folderId">The shared folder's id or the id of a folder below it.</param>
    /// <param name="unlockTicket">The visitor's unlock ticket, if they have one.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The folder.</returns>
    /// <exception cref="NodeNotFoundException">The link does not work, or there is no such folder in it.</exception>
    /// <exception cref="ShareLinkLockedException">The visitor has not entered the password.</exception>
    public async Task<PublicFolder> GetFolderAsync(string token, Guid folderId, string? unlockTicket, CancellationToken cancellationToken)
    {
        var (path, start, grants, creator) = await GetNodeInLinkAsync(token, folderId, NodeKind.Folder, unlockTicket, cancellationToken);
        var metadata = _metadataStore;
        var children = await metadata.GetChildrenAsync(folderId, cancellationToken);
        if (path[^1].OwnerId != creator.Id)
        {
            grants = [.. grants, .. await metadata.GetGrantsAsync([.. children.Select(n => n.Id)], cancellationToken)];
        }

        var visibleChildren = children.Where(n => AccessResolver.Resolve([.. path, n], grants, creator) >= AccessLevel.Share).ToList();
        // shortcut: counts children a closer grant hides from the link, only the number leaks; filter per child if that matters.
        var childCounts = await metadata.GetChildCountsAsync([.. visibleChildren.Where(n => n.Kind == NodeKind.Folder).Select(n => n.Id)], cancellationToken);
        var thumbnailCheck = _thumbnailService.CreateCheck();
        return new PublicFolder(
            [.. path.Skip(start).Select(PublicNode.From)],
            [.. visibleChildren
                .OrderBy(n => n.Kind)
                .ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(n => PublicNode.From(n) with { ItemCount = n.Kind == NodeKind.Folder ? childCounts.GetValueOrDefault(n.Id) : null, HasThumbnail = thumbnailCheck.HasThumbnail(n) })]);
    }

    /// <summary>Returns a file inside a link and opens its content.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="fileId">The shared file's id or the id of a file below the shared folder.</param>
    /// <param name="unlockTicket">The visitor's unlock ticket, if they have one.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The file and its content; the caller disposes the stream.</returns>
    /// <exception cref="NodeNotFoundException">The link does not work, or there is no such file in it.</exception>
    /// <exception cref="ShareLinkLockedException">The visitor has not entered the password.</exception>
    public async Task<(Node File, Stream Content)> OpenFileAsync(string token, Guid fileId, string? unlockTicket, CancellationToken cancellationToken)
    {
        var file = await GetFileAsync(token, fileId, unlockTicket, cancellationToken);
        return (file, await _blobStore.OpenReadAsync(file.BlobId!, cancellationToken));
    }

    /// <summary>Returns the shared file or a file below the shared folder.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="fileId">The file's id.</param>
    /// <param name="unlockTicket">The visitor's unlock ticket, if they have one.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The file.</returns>
    /// <exception cref="NodeNotFoundException">The link does not work, or there is no such file in it.</exception>
    /// <exception cref="ShareLinkLockedException">The visitor has not entered the password.</exception>
    public async Task<Node> GetFileAsync(string token, Guid fileId, string? unlockTicket, CancellationToken cancellationToken)
    {
        return (await GetNodeInLinkAsync(token, fileId, NodeKind.File, unlockTicket, cancellationToken)).Path[^1];
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _unlockRateLimiter.Dispose();
    }

    /// <summary>Finds a working link: not expired, and its creator may still share the node.</summary>
    private async Task<(ShareLink ShareLink, IReadOnlyList<Node> Path, UserAccount Creator)> ResolveAsync(string token, CancellationToken cancellationToken)
    {
        var metadata = _metadataStore;
        var shareLink = await _shareLinkStore.GetAsync(token, cancellationToken);
        if (shareLink is null || shareLink.Expires <= _timeProvider.GetUtcNow())
        {
            throw new NodeNotFoundException(NotFoundMessage);
        }

        var path = await metadata.GetPathAsync(shareLink.NodeId, cancellationToken);
        if (path.Count == 0)
        {
            // The node is gone for good, so its link can never work again.
            await _shareLinkStore.RemoveByTokenAsync(shareLink.Token, cancellationToken);
            throw new NodeNotFoundException(NotFoundMessage);
        }

        var creator = await _userStore.GetUserAsync(shareLink.CreatedBy, cancellationToken);
        if (creator is null || creator.IsDisabled)
        {
            throw new NodeNotFoundException(NotFoundMessage);
        }

        var grants = path[^1].OwnerId == creator.Id ? [] : await metadata.GetGrantsAsync([.. path.Select(n => n.Id)], cancellationToken);
        return AccessResolver.Resolve(path, grants, creator) < AccessLevel.Share
            ? throw new NodeNotFoundException(NotFoundMessage)
            : (shareLink, path, creator);
    }

    /// <summary>
    /// Returns a node in an opened link with what it takes to work out the creator's access below it.
    /// Grants closer to the node than the link count: where they leave the creator less than share
    /// access, the node is not part of the link.
    /// </summary>
    /// <param name="token">The link's token.</param>
    /// <param name="nodeId">The node's id.</param>
    /// <param name="nodeKind">The kind the node must have; <see langword="null"/> for either.</param>
    /// <param name="unlockTicket">The ticket from the unlock cookie, if any.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The node's full path, the index of the shared node in it, the grants on the path, and the creator.</returns>
    internal async Task<(IReadOnlyList<Node> Path, int Start, IReadOnlyList<Grant> Grants, UserAccount Creator)> GetNodeInLinkAsync(
        string token, Guid nodeId, NodeKind? nodeKind, string? unlockTicket, CancellationToken cancellationToken)
    {
        var (shareLink, _, creator) = await ResolveAsync(token, cancellationToken);
        if (!IsUnlocked(shareLink, unlockTicket))
        {
            throw new ShareLinkLockedException("Enter the link's password first.");
        }

        var metadata = _metadataStore;
        var path = await metadata.GetPathAsync(nodeId, cancellationToken);
        var start = path.Select(n => n.Id).ToList().IndexOf(shareLink.NodeId);
        IReadOnlyList<Grant> grants = start < 0 || path[^1].OwnerId == creator.Id ? [] : await metadata.GetGrantsAsync([.. path.Select(n => n.Id)], cancellationToken);
        return start < 0 || (nodeKind is not null && path[^1].Kind != nodeKind) || AccessResolver.Resolve(path, grants, creator) < AccessLevel.Share
            ? throw new NodeNotFoundException($"There is no {nodeKind?.ToString().ToLowerInvariant() ?? "folder or file"} with id {nodeId} in this link.")
            : (path, start, grants, creator);
    }

    private string CreateTicket(ShareLink shareLink)
    {
        return _timeLimitedDataProtector.Protect(TicketContent(shareLink), _timeProvider.GetUtcNow() + _unlockLifetime);
    }

    private bool IsUnlocked(ShareLink shareLink, string? unlockTicket)
    {
        if (shareLink.PasswordHash is null)
        {
            return true;
        }

        if (string.IsNullOrEmpty(unlockTicket))
        {
            return false;
        }

        try
        {
            return _timeLimitedDataProtector.Unprotect(unlockTicket, out _) == TicketContent(shareLink);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static string TicketContent(ShareLink shareLink)
    {
        // The hash has its own salt, so a new password, even the same one again, makes old tickets useless.
        return shareLink.Token + "\n" + shareLink.PasswordHash;
    }
}
