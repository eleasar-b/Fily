using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Plugins.Files.Access;
using EByte.Fily.Plugins.Files.Downloads;
using EByte.Fily.Plugins.Files.Operations;
using EByte.Fily.Plugins.Files.Previews;
using EByte.Fily.Plugins.Files.Sharing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>
/// The HTTP API for folders and files, below <c>/api/ebyte.fily.files</c>. Every call acts for the signed-in
/// person: folders and files they may not read answer 404, missing rights 403.
/// </summary>
[ApiController]
[Route("")]
public sealed class FilesController : ControllerBase
{
    private readonly FileService _fileService;
    private readonly AccessService _accessService;
    private readonly ShareLinkService _shareLinkService;
    private readonly NodeOperationService _nodeOperationService;
    private readonly ZipDownloadService _zipDownloadService;
    private readonly ThumbnailService _thumbnailService;

    /// <summary>Creates the controller.</summary>
    /// <param name="fileService">Reads and changes the file tree.</param>
    /// <param name="accessService">Shows and changes who has access.</param>
    /// <param name="shareLinkService">Shows and changes share links.</param>
    /// <param name="nodeOperationService">Renames, moves, copies and deletes.</param>
    /// <param name="zipDownloadService">Builds ZIP downloads.</param>
    /// <param name="thumbnailService">Makes and opens thumbnails.</param>
    public FilesController(
        FileService fileService, AccessService accessService, ShareLinkService shareLinkService, NodeOperationService nodeOperationService,
        ZipDownloadService zipDownloadService, ThumbnailService thumbnailService)
    {
        _fileService = fileService;
        _accessService = accessService;
        _shareLinkService = shareLinkService;
        _nodeOperationService = nodeOperationService;
        _zipDownloadService = zipDownloadService;
        _thumbnailService = thumbnailService;
    }

    private UserAccount UserAccount => HttpContext.GetUserAccount();

    /// <summary>Returns the signed-in person's home folder.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The home folder.</returns>
    [HttpGet("folders/root")]
    public Task<NodeItem> GetRoot(CancellationToken cancellationToken)
    {
        return _fileService.GetHomeAsync(UserAccount, cancellationToken);
    }

    /// <summary>Returns a folder.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The folder.</returns>
    [HttpGet("folders/{folderId:guid}")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public Task<NodeItem> GetFolder(Guid folderId, CancellationToken cancellationToken)
    {
        return _fileService.GetFolderAsync(folderId, UserAccount, cancellationToken);
    }

    /// <summary>Returns a folder and the folders above it that the person may read.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The highest readable folder first, the folder last.</returns>
    [HttpGet("folders/{folderId:guid}/path")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public Task<IReadOnlyList<NodeItem>> GetPath(Guid folderId, CancellationToken cancellationToken)
    {
        return _fileService.GetPathAsync(folderId, UserAccount, cancellationToken);
    }

    /// <summary>Returns the folders and files in a folder.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Folders first, then files, each by name.</returns>
    [HttpGet("folders/{folderId:guid}/children")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public Task<IReadOnlyList<NodeItem>> GetChildren(Guid folderId, CancellationToken cancellationToken)
    {
        return _fileService.GetChildrenAsync(folderId, UserAccount, cancellationToken);
    }

    /// <summary>Creates a folder.</summary>
    /// <param name="folderId">The id of the folder to create it in.</param>
    /// <param name="createFolderRequest">The new folder's name.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new folder.</returns>
    [HttpPost("folders/{folderId:guid}/children")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems),
        nameof(FilesProblems.NameMissing), nameof(FilesProblems.NameTooLong), nameof(FilesProblems.NameNotAllowed),
        nameof(FilesProblems.NameCharacters), nameof(FilesProblems.NameTaken), nameof(FilesProblems.AccessNeeded))]
    public async Task<ActionResult<NodeItem>> CreateFolder(Guid folderId, CreateFolderRequest createFolderRequest, CancellationToken cancellationToken)
    {
        var folder = await _fileService.CreateFolderAsync(folderId, createFolderRequest.Name, UserAccount, cancellationToken);
        return CreatedAtAction(nameof(GetFolder), new { folderId = folder.Id }, folder);
    }

    /// <summary>Returns the folders and files others have given the signed-in person access to.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Folders first, then files, each by name.</returns>
    [HttpGet("shared")]
    public Task<IReadOnlyList<NodeItem>> GetSharedWithMe(CancellationToken cancellationToken)
    {
        return _fileService.GetSharedWithMeAsync(UserAccount, cancellationToken);
    }

    /// <summary>Downloads a file.</summary>
    /// <param name="fileId">The file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The file's content.</returns>
    [HttpGet("{fileId:guid}/content")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public async Task<IActionResult> GetContent(Guid fileId, CancellationToken cancellationToken)
    {
        var (file, content) = await _fileService.OpenFileAsync(fileId, UserAccount, cancellationToken);
        return File(content, "application/octet-stream", file.Name, enableRangeProcessing: content.CanSeek);
    }

    /// <summary>Returns a file's thumbnail, made first if it is missing.</summary>
    /// <param name="fileId">The file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The thumbnail, or 404 if no generator can make one.</returns>
    [HttpGet("{fileId:guid}/thumbnail")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.NoThumbnail), nameof(FilesProblems.ThumbnailBusy))]
    public async Task<IActionResult> GetThumbnail(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await _fileService.GetFileAsync(fileId, UserAccount, cancellationToken);
        return await ThumbnailResults.ThumbnailAsync(_thumbnailService, Response, file, cancellationToken);
    }

    /// <summary>
    /// Downloads folders and files as one ZIP archive, streamed and uncompressed. Folders come with
    /// everything below them that the person may read; the trash is left out.
    /// </summary>
    /// <param name="ids">The folders' and files' ids.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The archive.</returns>
    [HttpGet("zip")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.DownloadSelection), nameof(FilesProblems.DownloadTooLarge))]
    public async Task<IActionResult> GetZip([FromQuery] Guid[] ids, CancellationToken cancellationToken)
    {
        var zipItems = await _zipDownloadService.CollectAsync(ids, UserAccount, cancellationToken);
        await _zipDownloadService.SendAsync(zipItems, Response, cancellationToken);
        return new EmptyResult();
    }

    /// <summary>
    /// Renames a folder or file or moves it into another folder of the same space; needs write access to
    /// its folder and to the target.
    /// </summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="moveRequest">The target folder and the new name; leave either out to keep it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpPatch("{nodeId:guid}")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems),
        nameof(FilesProblems.NameMissing), nameof(FilesProblems.NameTooLong), nameof(FilesProblems.NameNotAllowed),
        nameof(FilesProblems.NameCharacters), nameof(FilesProblems.NameTaken), nameof(FilesProblems.AccessNeeded),
        nameof(FilesProblems.ParentAccessNeeded), nameof(FilesProblems.HomeFolder), nameof(FilesProblems.OtherSpace),
        nameof(FilesProblems.IntoItself))]
    public async Task<IActionResult> Move(Guid nodeId, MoveRequest moveRequest, CancellationToken cancellationToken)
    {
        await _nodeOperationService.MoveAsync(nodeId, moveRequest.ParentId, moveRequest.Name, UserAccount, cancellationToken);
        return NoContent();
    }

    /// <summary>Copies a folder or file into a folder; needs read access to it and write access to the target.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="copyRequest">The target folder.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The copy.</returns>
    [HttpPost("{nodeId:guid}/copy")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound), nameof(FilyProblems.QuotaExceeded), nameof(FilyProblems.OwnerQuotaExceeded))]
    [ProducesProblems(typeof(FilesProblems),
        nameof(FilesProblems.NameTaken), nameof(FilesProblems.AccessNeeded), nameof(FilesProblems.HomeFolder),
        nameof(FilesProblems.IntoItself), nameof(FilesProblems.CopyTooLarge))]
    public async Task<ActionResult<NodeItem>> Copy(Guid nodeId, CopyRequest copyRequest, CancellationToken cancellationToken)
    {
        var copy = await _nodeOperationService.CopyAsync(nodeId, copyRequest.ParentId, UserAccount, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, copy);
    }

    /// <summary>Moves a folder or file to the trash; needs write access to its folder.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpDelete("{nodeId:guid}")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.HomeFolder), nameof(FilesProblems.ParentAccessNeeded))]
    public async Task<IActionResult> Delete(Guid nodeId, CancellationToken cancellationToken)
    {
        await _nodeOperationService.TrashAsync(nodeId, UserAccount, cancellationToken);
        return NoContent();
    }

    /// <summary>Returns who has access to a folder or file; needs manage access.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The owner and the grants.</returns>
    [HttpGet("{nodeId:guid}/access")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.AccessNeeded))]
    public Task<AccessList> GetAccess(Guid nodeId, CancellationToken cancellationToken)
    {
        return _accessService.GetAccessListAsync(nodeId, UserAccount, cancellationToken);
    }

    /// <summary>Gives a person or group access to a folder or file; needs manage access.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="setGrantRequest">Whom to give which access.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Who has access now.</returns>
    [HttpPut("{nodeId:guid}/access")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems),
        nameof(FilesProblems.AccessNeeded), nameof(FilesProblems.GroupNameLength), nameof(FilesProblems.UnknownPerson),
        nameof(FilesProblems.OwnerAccess))]
    public Task<AccessList> SetAccess(Guid nodeId, SetGrantRequest setGrantRequest, CancellationToken cancellationToken)
    {
        return _accessService.SetGrantAsync(nodeId, setGrantRequest, UserAccount, cancellationToken);
    }

    /// <summary>Removes a person's or group's grant on a folder or file; needs manage access.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="principalKind">Whether <paramref name="principalId"/> is a person or a group.</param>
    /// <param name="principalId">The person's account id or the group's name.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Who has access now.</returns>
    [HttpDelete("{nodeId:guid}/access")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.AccessNeeded))]
    public Task<AccessList> RemoveAccess(Guid nodeId, [FromQuery] PrincipalKind principalKind, [FromQuery] string principalId, CancellationToken cancellationToken)
    {
        return _accessService.RemoveGrantAsync(nodeId, principalKind, principalId, UserAccount, cancellationToken);
    }

    /// <summary>Returns the share links the signed-in person created that still work for them.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The links, newest first.</returns>
    [HttpGet("links")]
    public Task<IReadOnlyList<ShareLinkOverviewItem>> GetMyLinks(CancellationToken cancellationToken)
    {
        return _shareLinkService.GetMineAsync(UserAccount, cancellationToken);
    }

    /// <summary>Returns a folder's or file's share link; needs share access.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The link, or 204 if it has none.</returns>
    [HttpGet("{nodeId:guid}/link")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.AccessNeeded))]
    public Task<ShareLinkItem?> GetLink(Guid nodeId, CancellationToken cancellationToken)
    {
        return _shareLinkService.GetAsync(nodeId, UserAccount, cancellationToken);
    }

    /// <summary>Creates a folder's or file's share link or changes its expiry and password; needs share access.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="setShareLinkRequest">The link's settings.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The link.</returns>
    [HttpPut("{nodeId:guid}/link")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound), nameof(FilyProblems.Conflict))]
    [ProducesProblems(typeof(FilesProblems),
        nameof(FilesProblems.AccessNeeded), nameof(FilesProblems.HomeFolder), nameof(FilesProblems.ExpiryPassed),
        nameof(FilesProblems.PasswordMissing), nameof(FilesProblems.PasswordLength))]
    public Task<ShareLinkItem> SetLink(Guid nodeId, SetShareLinkRequest setShareLinkRequest, CancellationToken cancellationToken)
    {
        return _shareLinkService.SetAsync(nodeId, setShareLinkRequest, UserAccount, cancellationToken);
    }

    /// <summary>Removes a folder's or file's share link; needs share access.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpDelete("{nodeId:guid}/link")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.AccessNeeded))]
    public async Task<IActionResult> RemoveLink(Guid nodeId, CancellationToken cancellationToken)
    {
        await _shareLinkService.RemoveAsync(nodeId, UserAccount, cancellationToken);
        return NoContent();
    }
}
