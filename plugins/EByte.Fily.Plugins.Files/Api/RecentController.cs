using EByte.Fily.Contracts.Identity;
using EByte.Fily.Plugins.Files.Recent;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>The HTTP API of the signed-in person's recently changed files, at <c>/api/files/recent</c>.</summary>
[ApiController]
[FilesExceptionFilter]
[Route("recent")]
public sealed class RecentController : ControllerBase
{
    private readonly RecentFileService _recentFileService;

    /// <summary>Creates the controller.</summary>
    /// <param name="recentFileService">Finds recently changed files.</param>
    public RecentController(RecentFileService recentFileService)
    {
        _recentFileService = recentFileService;
    }

    /// <summary>Returns the files the person may read, most recently changed first.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The files.</returns>
    [HttpGet("")]
    public Task<IReadOnlyList<RecentFileItem>> GetRecent(CancellationToken cancellationToken)
    {
        return _recentFileService.GetRecentAsync(HttpContext.GetUserAccount(), cancellationToken);
    }
}
