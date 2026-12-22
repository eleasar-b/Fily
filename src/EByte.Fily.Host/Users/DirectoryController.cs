using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Users;

/// <summary>The directory of people and groups to give access to.</summary>
/// <param name="userStore">Stores the accounts.</param>
[ApiController]
// One section for the host in the API documentation, next to one per plug-in controller.
[Tags("Fily")]
internal sealed class DirectoryController(IUserStore userStore) : ControllerBase
{
    private const int DirectoryLimit = 10;

    /// <summary>Returns the groups and enabled people whose name (or a person's email) contains <paramref name="query"/>.</summary>
    /// <param name="query">The text to look for; shorter than two characters finds nothing.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The groups first, then the people.</returns>
    [HttpGet("/api/directory")]
    public async Task<DirectoryEntry[]> SearchAsync(string? query, CancellationToken cancellationToken)
    {
        query = query?.Trim() ?? "";
        if (query.Length < 2)
        {
            return [];
        }

        var userAccounts = await userStore.SearchUsersAsync(query, DirectoryLimit, cancellationToken);
        var groups = await userStore.SearchGroupsAsync(query, DirectoryLimit, cancellationToken);
        return groups.Select(g => new DirectoryEntry(nameof(PrincipalKind.Group), g, g, null))
            .Concat(userAccounts.Where(u => !u.IsDisabled).Select(u => new DirectoryEntry(nameof(PrincipalKind.User), u.Id.ToString(), u.Name, u.Email)))
            .ToArray();
    }
}
