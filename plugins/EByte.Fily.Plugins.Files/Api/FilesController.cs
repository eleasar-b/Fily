using EByte.Fily.Contracts.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>The HTTP API for folders and files, below <c>/api/files</c>.</summary>
[ApiController]
[FilesExceptionFilter]
[Route("")]
public sealed class FilesController : ControllerBase
{
    private readonly FileService _fileService;

    /// <summary>Creates the controller.</summary>
    /// <param name="fileService">Reads and changes the file tree.</param>
    public FilesController(FileService fileService)
    {
        _fileService = fileService;
    }

    /// <summary>Returns the root folder.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The root folder.</returns>
    [HttpGet("folders/root")]
    public Task<Node> GetRoot(CancellationToken cancellationToken)
    {
        return _fileService.GetRootAsync(cancellationToken);
    }

    /// <summary>Returns a folder.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The folder.</returns>
    [HttpGet("folders/{folderId:guid}")]
    public Task<Node> GetFolder(Guid folderId, CancellationToken cancellationToken)
    {
        return _fileService.GetFolderAsync(folderId, cancellationToken);
    }

    /// <summary>Returns the folders and files in a folder.</summary>
    /// <param name="folderId">The folder's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Folders first, then files, each by name.</returns>
    [HttpGet("folders/{folderId:guid}/children")]
    public Task<IReadOnlyList<Node>> GetChildren(Guid folderId, CancellationToken cancellationToken)
    {
        return _fileService.GetChildrenAsync(folderId, cancellationToken);
    }

    /// <summary>Creates a folder.</summary>
    /// <param name="folderId">The id of the folder to create it in.</param>
    /// <param name="createFolderRequest">The new folder's name.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new folder.</returns>
    [HttpPost("folders/{folderId:guid}/children")]
    public async Task<ActionResult<Node>> CreateFolder(Guid folderId, CreateFolderRequest createFolderRequest, CancellationToken cancellationToken)
    {
        var folder = await _fileService.CreateFolderAsync(folderId, createFolderRequest.Name, cancellationToken);
        return CreatedAtAction(nameof(GetFolder), new { folderId = folder.Id }, folder);
    }

    /// <summary>Downloads a file.</summary>
    /// <param name="fileId">The file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The file's content.</returns>
    [HttpGet("{fileId:guid}/content")]
    public async Task<IActionResult> GetContent(Guid fileId, CancellationToken cancellationToken)
    {
        var (file, content) = await _fileService.OpenFileAsync(fileId, cancellationToken);
        return File(content, "application/octet-stream", file.Name, enableRangeProcessing: content.CanSeek);
    }
}
