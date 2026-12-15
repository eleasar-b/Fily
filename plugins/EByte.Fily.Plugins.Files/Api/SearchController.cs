using EByte.Fily.Contracts.Identity;
using EByte.Fily.Plugins.Files.Search;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>The HTTP API to find folders and files by name, at <c>/api/files/search</c>.</summary>
[ApiController]
[FilesExceptionFilter]
[Route("search")]
public sealed class SearchController : ControllerBase
{
    private readonly SearchService _searchService;

    /// <summary>Creates the controller.</summary>
    /// <param name="searchService">Finds folders and files.</param>
    public SearchController(SearchService searchService)
    {
        _searchService = searchService;
    }

    /// <summary>Finds the signed-in person's folders and files, and those shared with them, whose name contains a text.</summary>
    /// <param name="q">The text.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>At most 50 items, folders first, then by name; 400 for an empty text.</returns>
    [HttpGet("")]
    public Task<IReadOnlyList<SearchItem>> Search([FromQuery] string? q, CancellationToken cancellationToken)
    {
        return _searchService.SearchAsync(q, HttpContext.GetUserAccount(), cancellationToken);
    }
}
