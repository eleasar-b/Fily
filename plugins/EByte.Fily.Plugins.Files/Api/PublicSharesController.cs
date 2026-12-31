using EByte.Fily.Contracts.Problems;
using EByte.Fily.Plugins.Files.Downloads;
using EByte.Fily.Plugins.Files.Previews;
using EByte.Fily.Plugins.Files.Sharing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>
/// The HTTP API of share links below <c>/api/ebyte.fily.files/public/{token}</c>, for anyone who has a link,
/// without sign-in. A link that does not work answers 404, a missing or wrong password 403. The right
/// password sets a cookie that holds the unlock ticket, valid for this link only.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("public/{token}")]
public sealed class PublicSharesController : ControllerBase
{
    private const string UnlockCookieName = "fily_link";

    private readonly PublicShareService _publicShareService;
    private readonly ZipDownloadService _zipDownloadService;
    private readonly ThumbnailService _thumbnailService;

    /// <summary>Creates the controller.</summary>
    /// <param name="publicShareService">Opens share links.</param>
    /// <param name="zipDownloadService">Builds ZIP downloads.</param>
    /// <param name="thumbnailService">Makes and opens thumbnails.</param>
    public PublicSharesController(PublicShareService publicShareService, ZipDownloadService zipDownloadService, ThumbnailService thumbnailService)
    {
        _publicShareService = publicShareService;
        _zipDownloadService = zipDownloadService;
        _thumbnailService = thumbnailService;
    }

    private string? UnlockTicket => Request.Cookies[UnlockCookieName];

    /// <summary>Returns what the link's visitors see before they open it.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The shared folder or file and whether the password is needed.</returns>
    [HttpGet("")]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.LinkNotFound))]
    public Task<PublicShare> GetShare(string token, CancellationToken cancellationToken)
    {
        return _publicShareService.GetShareAsync(token, UnlockTicket, cancellationToken);
    }

    /// <summary>Checks the link's password; the right one sets the unlock cookie.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="unlockRequest">The password.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpPost("unlock")]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.LinkNotFound), nameof(FilesProblems.TooManyAttempts), nameof(FilesProblems.WrongPassword))]
    public async Task<IActionResult> Unlock(string token, UnlockRequest unlockRequest, CancellationToken cancellationToken)
    {
        var unlockTicket = await _publicShareService.UnlockAsync(token, unlockRequest.Password, cancellationToken);
        Response.Cookies.Append(UnlockCookieName, unlockTicket, new CookieOptions
        {
            // Only this link's API gets it; the ticket inside expires on its own.
            Path = $"{Request.PathBase}/api/ebyte.fily.files/public/{token}",
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
        });
        return NoContent();
    }

    /// <summary>Returns the shared folder or a folder below it, with its contents.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The folder.</returns>
    [HttpGet("folders/{folderId:guid}")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.LinkNotFound), nameof(FilesProblems.PasswordRequired))]
    public Task<PublicFolder> GetFolder(string token, Guid folderId, CancellationToken cancellationToken)
    {
        return _publicShareService.GetFolderAsync(token, folderId, UnlockTicket, cancellationToken);
    }

    /// <summary>Downloads the shared file or a file below the shared folder.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="fileId">The file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The file's content.</returns>
    [HttpGet("files/{fileId:guid}/content")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.LinkNotFound), nameof(FilesProblems.PasswordRequired))]
    public async Task<IActionResult> GetContent(string token, Guid fileId, CancellationToken cancellationToken)
    {
        var (file, content) = await _publicShareService.OpenFileAsync(token, fileId, UnlockTicket, cancellationToken);
        return File(content, "application/octet-stream", file.Name, enableRangeProcessing: content.CanSeek);
    }

    /// <summary>Returns the thumbnail of the shared file or of a file below the shared folder.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="fileId">The file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The thumbnail, or 404 if no generator can make one.</returns>
    [HttpGet("files/{fileId:guid}/thumbnail")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.LinkNotFound), nameof(FilesProblems.PasswordRequired), nameof(FilesProblems.NoThumbnail), nameof(FilesProblems.ThumbnailBusy))]
    public async Task<IActionResult> GetThumbnail(string token, Guid fileId, CancellationToken cancellationToken)
    {
        var file = await _publicShareService.GetFileAsync(token, fileId, UnlockTicket, cancellationToken);
        return await ThumbnailResults.ThumbnailAsync(_thumbnailService, Response, file, cancellationToken);
    }

    /// <summary>Downloads folders and files in the link as one ZIP archive, streamed and uncompressed.</summary>
    /// <param name="token">The link's token.</param>
    /// <param name="ids">The folders' and files' ids.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The archive.</returns>
    [HttpGet("zip")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems),
        nameof(FilesProblems.LinkNotFound), nameof(FilesProblems.PasswordRequired), nameof(FilesProblems.DownloadSelection),
        nameof(FilesProblems.DownloadTooLarge))]
    public async Task<IActionResult> GetZip(string token, [FromQuery] Guid[] ids, CancellationToken cancellationToken)
    {
        var zipItems = await _zipDownloadService.CollectSharedAsync(token, ids, UnlockTicket, cancellationToken);
        await _zipDownloadService.SendAsync(zipItems, Response, cancellationToken);
        return new EmptyResult();
    }
}
