using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Plugins.Files.Trash;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Plugins.Files.Api;

/// <summary>The HTTP API of the signed-in person's trash, below <c>/api/ebyte.fily.files/trash</c>.</summary>
[ApiController]
[Route("trash")]
public sealed class TrashController : ControllerBase
{
    private readonly TrashService _trashService;

    /// <summary>Creates the controller.</summary>
    /// <param name="trashService">Shows, restores and removes what is in the trash.</param>
    public TrashController(TrashService trashService)
    {
        _trashService = trashService;
    }

    private UserAccount UserAccount => HttpContext.GetUserAccount();

    /// <summary>Returns what is in the trash.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The items, most recently deleted first.</returns>
    [HttpGet("")]
    public Task<IReadOnlyList<TrashItem>> GetTrash(CancellationToken cancellationToken)
    {
        return _trashService.GetTrashAsync(UserAccount, cancellationToken);
    }

    /// <summary>Returns how long the trash keeps what is in it.</summary>
    /// <returns>The retention in days.</returns>
    [HttpGet("retention")]
    public TrashRetention GetRetention()
    {
        return new TrashRetention(_trashService.GetRetentionDays());
    }

    /// <summary>Takes a folder or file out of the trash, back where it was.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpPost("{nodeId:guid}/restore")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.NameTaken))]
    public async Task<IActionResult> Restore(Guid nodeId, CancellationToken cancellationToken)
    {
        await _trashService.RestoreAsync(nodeId, UserAccount, cancellationToken);
        return NoContent();
    }

    /// <summary>Removes a folder or file in the trash for good.</summary>
    /// <param name="nodeId">The folder's or file's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpDelete("{nodeId:guid}")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public async Task<IActionResult> Remove(Guid nodeId, CancellationToken cancellationToken)
    {
        await _trashService.RemoveAsync(nodeId, UserAccount, cancellationToken);
        return NoContent();
    }

    /// <summary>Removes everything in the trash for good.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204.</returns>
    [HttpDelete("")]
    public async Task<IActionResult> EmptyTrash(CancellationToken cancellationToken)
    {
        await _trashService.EmptyAsync(UserAccount, cancellationToken);
        return NoContent();
    }
}
