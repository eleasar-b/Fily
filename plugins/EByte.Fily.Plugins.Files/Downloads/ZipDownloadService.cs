using System.IO.Compression;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Storage;
using EByte.Fily.Plugins.Files.Access;
using EByte.Fily.Plugins.Files.Sharing;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace EByte.Fily.Plugins.Files.Downloads;

/// <summary>
/// Downloads folders and files as one ZIP archive. The archive is streamed as it is written, without a
/// temporary file, stored without compression (most large files are compressed already), and in ZIP64
/// where an entry or the archive passes 4 GiB. Only what the person could open one by one goes in;
/// the trash never does.
/// </summary>
public sealed class ZipDownloadService
{
    /// <summary>The most folders and files in one archive.</summary>
    // shortcut: everything is listed before the first byte goes out, so the list must fit in memory; stream the listing if larger downloads are needed.
    internal const int MaxItems = 50_000;

    private const string HomeFolderName = "Files";

    private readonly IMetadataStore _metadataStore;
    private readonly IBlobStore _blobStore;
    private readonly FileService _fileService;
    private readonly PublicShareService _publicShareService;

    /// <summary>Creates the service.</summary>
    /// <param name="metadataStore">The metadata store.</param>
    /// <param name="blobStore">The blob store.</param>
    /// <param name="fileService">Checks a person's access.</param>
    /// <param name="publicShareService">Checks access through share links.</param>
    public ZipDownloadService(IMetadataStore metadataStore, IBlobStore blobStore, FileService fileService, PublicShareService publicShareService)
    {
        _metadataStore = metadataStore;
        _blobStore = blobStore;
        _fileService = fileService;
        _publicShareService = publicShareService;
    }

    /// <summary>Lists what goes into a person's download, before anything is written.</summary>
    /// <param name="nodeIds">The folders and files to download.</param>
    /// <param name="userAccount">The person; they need read access to each.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The archive's entries.</returns>
    /// <exception cref="NodeNotFoundException">A folder or file does not exist for the person.</exception>
    /// <exception cref="ArgumentException">Nothing or too much is asked for.</exception>
    public async Task<IReadOnlyList<ZipItem>> CollectAsync(IReadOnlyCollection<Guid> nodeIds, UserAccount userAccount, CancellationToken cancellationToken)
    {
        CheckCount(nodeIds);
        var zipItems = new List<ZipItem>();
        foreach (var nodeId in nodeIds.Distinct())
        {
            var nodeAccess = await _fileService.GetAccessAsync(nodeId, null, userAccount, AccessLevel.Read, cancellationToken);
            await AddAsync(zipItems, nodeAccess.Path, nodeAccess.Grants, userAccount, AccessLevel.Read, cancellationToken);
        }

        return zipItems;
    }

    /// <summary>Lists what goes into a download through a share link, before anything is written.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="nodeIds">The folders and files in the link to download.</param>
    /// <param name="unlockTicket">The ticket from the unlock cookie, if any.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The archive's entries.</returns>
    /// <exception cref="NodeNotFoundException">A folder or file is not part of the link.</exception>
    /// <exception cref="ShareLinkLockedException">The link needs its password first.</exception>
    /// <exception cref="ArgumentException">Nothing or too much is asked for.</exception>
    public async Task<IReadOnlyList<ZipItem>> CollectSharedAsync(string token, IReadOnlyCollection<Guid> nodeIds, string? unlockTicket, CancellationToken cancellationToken)
    {
        CheckCount(nodeIds);
        var zipItems = new List<ZipItem>();
        foreach (var nodeId in nodeIds.Distinct())
        {
            // Through a link, everything the creator may share is visible, as when browsing the link.
            var (path, _, grants, creator) = await _publicShareService.GetNodeInLinkAsync(token, nodeId, null, unlockTicket, cancellationToken);
            await AddAsync(zipItems, path, grants, creator, AccessLevel.Share, cancellationToken);
        }

        return zipItems;
    }

    /// <summary>Sends the archive as a response, named after its only top-level folder or file if it has one.</summary>
    /// <param name="zipItems">The archive's entries.</param>
    /// <param name="httpResponse">The response; nothing may have been sent yet.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the archive is sent.</returns>
    internal async Task SendAsync(IReadOnlyList<ZipItem> zipItems, HttpResponse httpResponse, CancellationToken cancellationToken)
    {
        var topLevel = zipItems.Where(z => z.Path.IndexOf('/', StringComparison.Ordinal) is var slash && (slash < 0 || slash == z.Path.Length - 1)).Take(2).ToList();
        var contentDispositionHeaderValue = new ContentDispositionHeaderValue("attachment");
        contentDispositionHeaderValue.SetHttpFileName(topLevel.Count == 1 ? topLevel[0].Path.TrimEnd('/') + ".zip" : "download.zip");
        httpResponse.ContentType = "application/zip";
        httpResponse.Headers.ContentDisposition = contentDispositionHeaderValue.ToString();
        await WriteAsync(zipItems, httpResponse.Body, cancellationToken);
    }

    /// <summary>Writes the archive. Every write is asynchronous, as ASP.NET Core requires for response bodies.</summary>
    /// <param name="zipItems">The archive's entries.</param>
    /// <param name="output">Where the archive goes; it may be unseekable, and stays open.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the archive is written.</returns>
    public async Task WriteAsync(IReadOnlyList<ZipItem> zipItems, Stream output, CancellationToken cancellationToken)
    {
        await using var zipArchive = await ZipArchive.CreateAsync(output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellationToken);
        foreach (var zipItem in zipItems)
        {
            var zipArchiveEntry = zipArchive.CreateEntry(zipItem.Path, CompressionLevel.NoCompression);
            zipArchiveEntry.LastWriteTime = zipItem.Modified;
            // Opened even for folders: an entry left unopened is written synchronously when the next one starts.
            await using var entryStream = await zipArchiveEntry.OpenAsync(cancellationToken);
            if (zipItem.BlobId is not null)
            {
                await using var content = await _blobStore.OpenReadAsync(zipItem.BlobId, cancellationToken);
                await content.CopyToAsync(entryStream, cancellationToken);
            }
        }
    }

    private static void CheckCount(IReadOnlyCollection<Guid> nodeIds)
    {
        if (nodeIds.Count == 0 || nodeIds.Count > MaxItems)
        {
            throw new ArgumentException($"Choose between 1 and {MaxItems} folders or files.", nameof(nodeIds));
        }
    }

    /// <summary>Adds a folder or file and, for a folder, everything below it that the principal may see.</summary>
    private async Task AddAsync(List<ZipItem> zipItems, IReadOnlyList<Node> path, IReadOnlyList<Grant> grants, UserAccount principal, AccessLevel requiredAccessLevel, CancellationToken cancellationToken)
    {
        var root = path[^1];
        if (root.Kind == NodeKind.File)
        {
            Add(zipItems, new ZipItem(root.Name, root.BlobId, root.Modified));
            return;
        }

        // A home folder has no name of its own.
        var rootPrefix = (root.Name.Length == 0 ? HomeFolderName : root.Name) + "/";
        Add(zipItems, new ZipItem(rootPrefix, null, root.Modified));
        var metadata = _metadataStore;
        // One more than fits, to tell a full archive from one that is too large.
        var descendants = await metadata.GetDescendantsAsync(root.Id, MaxItems - zipItems.Count + 1, cancellationToken);
        // A space has one owner throughout, and the owner may see everything in it.
        var grantsByNode = root.OwnerId == principal.Id
            ? null
            : grants.Concat(await metadata.GetGrantsAsync([.. descendants.Select(n => n.Id)], cancellationToken)).ToLookup(g => g.NodeId);
        var childrenByParent = descendants.ToLookup(n => n.ParentId);
        var folders = new Stack<(List<Node> Path, string Prefix)>([([.. path], rootPrefix)]);
        while (folders.TryPop(out var folder))
        {
            foreach (var child in childrenByParent[folder.Path[^1].Id])
            {
                List<Node> childPath = [.. folder.Path, child];
                // Only the grants on the path, so a tree with many grants costs no more per node than a deep one.
                Grant[] pathGrants = grantsByNode is null ? [] : [.. childPath.SelectMany(n => grantsByNode[n.Id])];
                if (AccessResolver.Resolve(childPath, pathGrants, principal) < requiredAccessLevel)
                {
                    continue;
                }

                if (child.Kind == NodeKind.File)
                {
                    Add(zipItems, new ZipItem(folder.Prefix + child.Name, child.BlobId, child.Modified));
                }
                else
                {
                    Add(zipItems, new ZipItem(folder.Prefix + child.Name + "/", null, child.Modified));
                    folders.Push((childPath, folder.Prefix + child.Name + "/"));
                }
            }
        }
    }

    private static void Add(List<ZipItem> zipItems, ZipItem zipItem)
    {
        if (zipItems.Count == MaxItems)
        {
            throw new ArgumentException($"A download holds at most {MaxItems} folders and files. Download fewer at a time.");
        }

        zipItems.Add(zipItem);
    }
}
