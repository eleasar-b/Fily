using System.Globalization;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Problems;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Users;

/// <summary>Administers accounts, their quotas and the groups they belong to; administrators only.</summary>
[ApiController]
// One section for the host in the API documentation, next to one per plug-in controller.
[Tags("Fily")]
[Route("api/admin")]
[AdminOnly]
[ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.Forbidden))]
internal sealed class AdminUsersController : ControllerBase
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 200;

    private readonly AdminUsers _adminUsers;
    private readonly IUserStore _userStore;
    private readonly IClientEvents _clientEvents;

    /// <summary>Creates the controller.</summary>
    /// <param name="adminUsers">Builds the administration's view of accounts and groups.</param>
    /// <param name="userStore">Stores the accounts.</param>
    /// <param name="clientEvents">Tells people that their quota changed.</param>
    public AdminUsersController(AdminUsers adminUsers, IUserStore userStore, IClientEvents clientEvents)
    {
        _adminUsers = adminUsers;
        _userStore = userStore;
        _clientEvents = clientEvents;
    }

    /// <summary>Returns the counts and storage of all accounts.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The summary.</returns>
    [HttpGet("users/summary")]
    public async Task<AdminUserSummary> GetSummaryAsync(CancellationToken cancellationToken)
    {
        return _adminUsers.Summarize(await _adminUsers.GetAllAsync(cancellationToken));
    }

    /// <summary>Returns one page of the accounts in a segment whose name or email contains <paramref name="q"/>.</summary>
    /// <param name="segment">Which accounts to list; all if left out.</param>
    /// <param name="q">The text to look for in names and emails.</param>
    /// <param name="cursor">The <see cref="AdminUserPage.NextCursor"/> of the page before.</param>
    /// <param name="limit">The most accounts on the page, 1 to 200.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The page.</returns>
    [HttpGet("users")]
    [ProducesProblems(typeof(HostProblems), nameof(HostProblems.PageSize))]
    public async Task<ActionResult<AdminUserPage>> GetUsersAsync(UserSegment? segment, string? q, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var offset = 0;
        if (cursor is not null && !int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out offset))
        {
            throw new ProblemException(new FieldProblem("cursor", FilyProblems.InvalidValue));
        }

        if (limit is < 1 or > MaxPageSize)
        {
            throw new ProblemException(new FieldProblem("limit", HostProblems.PageSize, new ProblemParameter("max", MaxPageSize)));
        }

        var query = q?.Trim() ?? "";
        var matches = (await _adminUsers.GetAllAsync(cancellationToken))
            .Where(u => IsIn(u, segment ?? UserSegment.All))
            .Where(u => u.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || u.Email?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
        var pageSize = limit ?? DefaultPageSize;
        var page = matches.Skip(offset).Take(pageSize).ToList();
        var nextCursor = offset + pageSize < matches.Count ? (offset + pageSize).ToString(CultureInfo.InvariantCulture) : null;
        return new AdminUserPage(page, nextCursor);
    }

    /// <summary>Returns one account.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The account, or 404 Not Found.</returns>
    [HttpGet("users/{userId:guid}")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public async Task<ActionResult<AdminUser>> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _adminUsers.GetAsync(userId, cancellationToken) is { } adminUser ? adminUser : NotFound();
    }

    /// <summary>Sets an account's quota: the default, a custom one, or no limit.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="setQuotaRequest">The new quota.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The account, 400 Bad Request, or 404 Not Found.</returns>
    [HttpPut("users/{userId:guid}/quota")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(HostProblems), nameof(HostProblems.QuotaBytes))]
    public async Task<ActionResult<AdminUser>> SetQuotaAsync(Guid userId, SetQuotaRequest setQuotaRequest, CancellationToken cancellationToken)
    {
        var quota = setQuotaRequest switch
        {
            { Kind: QuotaKind.Default } => Quota.Default,
            { Kind: QuotaKind.NoLimit } => Quota.NoLimit,
            { Kind: QuotaKind.Custom, Bytes: >= 0 and var bytes } => Quota.Custom(bytes),
            { Kind: QuotaKind.Custom } => throw new ProblemException(new FieldProblem("bytes", HostProblems.QuotaBytes)),
            _ => throw new ProblemException(new FieldProblem("kind", FilyProblems.InvalidValue)),
        };

        if (!await _userStore.SetQuotaAsync(userId, quota, cancellationToken))
        {
            return NotFound();
        }

        await _clientEvents.RaiseAsync([userId], IClientEvents.StorageChanged);
        return await GetUserAsync(userId, cancellationToken);
    }

    /// <summary>Disables an account, so its owner can no longer sign in; administrators cannot disable themselves.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The account, 400 Bad Request, or 404 Not Found.</returns>
    [HttpPost("users/{userId:guid}/disable")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    [ProducesProblems(typeof(HostProblems), nameof(HostProblems.OwnAccount))]
    public async Task<ActionResult<AdminUser>> DisableAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == HttpContext.GetUserAccount().Id)
        {
            throw new ProblemException(HostProblems.OwnAccount);
        }

        return await _userStore.SetDisabledAsync(userId, true, cancellationToken) ? await GetUserAsync(userId, cancellationToken) : NotFound();
    }

    /// <summary>Enables a disabled account again.</summary>
    /// <param name="userId">The account's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The account, or 404 Not Found.</returns>
    [HttpPost("users/{userId:guid}/enable")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public async Task<ActionResult<AdminUser>> EnableAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _userStore.SetDisabledAsync(userId, false, cancellationToken) ? await GetUserAsync(userId, cancellationToken) : NotFound();
    }

    /// <summary>Returns the groups that accounts belong to.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The groups, by name.</returns>
    [HttpGet("groups")]
    public async Task<IReadOnlyList<AdminGroup>> GetGroupsAsync(CancellationToken cancellationToken)
    {
        return _adminUsers.GetGroups(await _adminUsers.GetAllAsync(cancellationToken));
    }

    /// <summary>Returns the members of a group. The name is a query parameter because group names may hold any character.</summary>
    /// <param name="name">The group's name.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The members, by name, or 404 Not Found if the group has none.</returns>
    [HttpGet("groups/members")]
    [ProducesProblems(typeof(FilyProblems), nameof(FilyProblems.NotFound))]
    public async Task<ActionResult<List<AdminUser>>> GetGroupMembersAsync([FromQuery] string name, CancellationToken cancellationToken)
    {
        var members = (await _adminUsers.GetAllAsync(cancellationToken)).Where(u => u.Groups.Contains(name, StringComparer.Ordinal)).ToList();
        return members.Count > 0 ? members : NotFound();
    }

    private static bool IsIn(AdminUser adminUser, UserSegment segment)
    {
        return segment switch
        {
            UserSegment.Admins => adminUser.IsAdmin,
            UserSegment.NearQuota => adminUser.IsNearQuota,
            UserSegment.Disabled => adminUser.IsDisabled,
            _ => true,
        };
    }
}
