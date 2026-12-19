using System.Globalization;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Hosting;

namespace EByte.Fily.Host.Users;

/// <summary>Maps the administration of accounts, quotas and groups; administrators only.</summary>
internal static class AdminUserEndpointRouteBuilderExtensions
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 200;

    /// <summary>
    /// Maps below <c>/api/admin/users</c> the summary, the paged accounts, one account, and setting
    /// its quota and disabling or enabling it; below <c>/api/admin/groups</c> the groups and their members.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapAdminUsers(this IEndpointRouteBuilder endpoints)
    {
        var admin = endpoints.MapGroup("/api/admin").AddEndpointFilter(async (endpointFilterInvocationContext, next) =>
        {
            return endpointFilterInvocationContext.HttpContext.GetUserAccount().IsAdmin
                ? await next(endpointFilterInvocationContext)
                : Results.StatusCode(StatusCodes.Status403Forbidden);
        });

        admin.MapGet("/users/summary", async (AdminUsers adminUsers, CancellationToken cancellationToken) =>
        {
            return adminUsers.Summarize(await adminUsers.GetAllAsync(cancellationToken));
        });

        admin.MapGet("/users", async (string? segment, string? q, string? cursor, int? limit, AdminUsers adminUsers, CancellationToken cancellationToken) =>
        {
            Func<AdminUser, bool>? inSegment = segment?.ToUpperInvariant() switch
            {
                null or "" or "ALL" => u => true,
                "ADMINS" => u => u.IsAdmin,
                "NEARQUOTA" => u => u.IsNearQuota,
                "DISABLED" => u => u.IsDisabled,
                _ => null,
            };
            var offset = 0;
            if (inSegment is null || (cursor is not null && !int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out offset)) || limit is < 1 or > MaxPageSize)
            {
                return Results.Problem($"segment must be all, admins, nearQuota or disabled, cursor one from an earlier page, and limit 1 to {MaxPageSize}.", statusCode: StatusCodes.Status400BadRequest);
            }

            var query = q?.Trim() ?? "";
            var matches = (await adminUsers.GetAllAsync(cancellationToken))
                .Where(inSegment)
                .Where(u => u.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || u.Email?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)
                .ToList();
            var pageSize = limit ?? DefaultPageSize;
            var page = matches.Skip(offset).Take(pageSize).ToList();
            var nextCursor = offset + pageSize < matches.Count ? (offset + pageSize).ToString(CultureInfo.InvariantCulture) : null;
            return Results.Ok(new AdminUserPage(page, nextCursor));
        });

        admin.MapGet("/users/{userId:guid}", async (Guid userId, AdminUsers adminUsers, CancellationToken cancellationToken) =>
        {
            return await adminUsers.GetAsync(userId, cancellationToken) is { } adminUser ? Results.Ok(adminUser) : Results.NotFound();
        });

        admin.MapPut("/users/{userId:guid}/quota", async (Guid userId, SetQuotaRequest setQuotaRequest, FilyStores filyStores, AdminUsers adminUsers, CancellationToken cancellationToken) =>
        {
            long? quotaBytes = setQuotaRequest.Kind switch
            {
                QuotaKind.Default => null,
                QuotaKind.NoLimit => UserAccount.NoQuotaLimit,
                _ => setQuotaRequest.Bytes,
            };
            if (setQuotaRequest.Kind == QuotaKind.Custom && setQuotaRequest.Bytes is null or < 0)
            {
                return Results.Problem("A custom quota needs a number of bytes, zero or more.", statusCode: StatusCodes.Status400BadRequest);
            }

            return await UpdateAsync(userId, u => u with { QuotaBytes = quotaBytes }, filyStores, adminUsers, cancellationToken);
        });

        admin.MapPost("/users/{userId:guid}/disable", async (Guid userId, HttpContext httpContext, FilyStores filyStores, AdminUsers adminUsers, CancellationToken cancellationToken) =>
        {
            if (userId == httpContext.GetUserAccount().Id)
            {
                return Results.Problem("You cannot disable your own account.", statusCode: StatusCodes.Status400BadRequest);
            }

            return await UpdateAsync(userId, u => u with { IsDisabled = true }, filyStores, adminUsers, cancellationToken);
        });

        admin.MapPost("/users/{userId:guid}/enable", async (Guid userId, FilyStores filyStores, AdminUsers adminUsers, CancellationToken cancellationToken) =>
        {
            return await UpdateAsync(userId, u => u with { IsDisabled = false }, filyStores, adminUsers, cancellationToken);
        });

        admin.MapGet("/groups", async (AdminUsers adminUsers, CancellationToken cancellationToken) =>
        {
            return adminUsers.GetGroups(await adminUsers.GetAllAsync(cancellationToken));
        });

        // Group names may hold any character, so the name is a query parameter rather than a path segment.
        admin.MapGet("/groups/members", async (string name, AdminUsers adminUsers, CancellationToken cancellationToken) =>
        {
            var members = (await adminUsers.GetAllAsync(cancellationToken)).Where(u => u.Groups.Contains(name, StringComparer.Ordinal)).ToList();
            return members.Count > 0 ? Results.Ok(members) : Results.NotFound();
        });
    }

    private static async Task<IResult> UpdateAsync(Guid userId, Func<UserAccount, UserAccount> change, FilyStores filyStores, AdminUsers adminUsers, CancellationToken cancellationToken)
    {
        var userStore = filyStores.Users;
        if (await userStore.GetUserAsync(userId, cancellationToken) is not { } userAccount)
        {
            return Results.NotFound();
        }

        userAccount = change(userAccount);
        await userStore.UpdateSettingsAsync(userAccount, cancellationToken);
        return Results.Ok(await adminUsers.ToAdminUserAsync(userAccount, cancellationToken));
    }
}
