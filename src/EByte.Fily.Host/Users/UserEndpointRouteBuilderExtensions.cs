using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Host.Hosting;

namespace EByte.Fily.Host.Users;

/// <summary>Maps the account endpoints: the directory for giving access, and the administration of accounts and quotas.</summary>
internal static class UserEndpointRouteBuilderExtensions
{
    private const int DirectoryLimit = 10;

    /// <summary>
    /// Maps <c>GET /api/directory?query=</c>, people and groups to give access to, and below
    /// <c>/api/admin/users</c> (administrators only) the list of accounts and the change of an
    /// account's quota and disabled flag.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapUsers(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/directory", async (string? query, FilyStores filyStores, CancellationToken cancellationToken) =>
        {
            query = query?.Trim() ?? "";
            if (query.Length < 2)
            {
                return Array.Empty<DirectoryEntry>();
            }

            var userStore = filyStores.Users;
            var userAccounts = await userStore.SearchUsersAsync(query, DirectoryLimit, cancellationToken);
            var groups = await userStore.SearchGroupsAsync(query, DirectoryLimit, cancellationToken);
            return groups.Select(g => new DirectoryEntry(nameof(PrincipalKind.Group), g, g, null))
                .Concat(userAccounts.Where(u => !u.IsDisabled).Select(u => new DirectoryEntry(nameof(PrincipalKind.User), u.Id.ToString(), u.Name, u.Email)))
                .ToArray();
        });

        var admin = endpoints.MapGroup("/api/admin/users").AddEndpointFilter(async (endpointFilterInvocationContext, next) =>
        {
            return endpointFilterInvocationContext.HttpContext.GetUserAccount().IsAdmin
                ? await next(endpointFilterInvocationContext)
                : Results.StatusCode(StatusCodes.Status403Forbidden);
        });

        admin.MapGet("", async (FilyStores filyStores, QuotaPolicy quotaPolicy, TimeProvider timeProvider, CancellationToken cancellationToken) =>
        {
            var userAccounts = await filyStores.Users.GetAllUsersAsync(cancellationToken);
            var storageUsage = await filyStores.Metadata.GetStorageUsageAsync(null, timeProvider.GetUtcNow(), cancellationToken);
            return new AdminUserList(quotaPolicy.DefaultQuotaBytes, [.. userAccounts.Select(u => ToAdminUser(u, quotaPolicy, storageUsage.GetValueOrDefault(u.Id)?.TotalBytes ?? 0))]);
        });

        admin.MapPut("/{userId:guid}", async (Guid userId, UpdateUserRequest updateUserRequest, HttpContext httpContext, FilyStores filyStores, QuotaPolicy quotaPolicy, TimeProvider timeProvider, CancellationToken cancellationToken) =>
        {
            if (updateUserRequest.QuotaBytes < 0)
            {
                return Results.Problem("The quota must not be negative.", statusCode: StatusCodes.Status400BadRequest);
            }

            if (updateUserRequest.IsDisabled && userId == httpContext.GetUserAccount().Id)
            {
                return Results.Problem("You cannot disable your own account.", statusCode: StatusCodes.Status400BadRequest);
            }

            var userStore = filyStores.Users;
            var userAccount = await userStore.GetUserAsync(userId, cancellationToken);
            if (userAccount is null)
            {
                return Results.NotFound();
            }

            userAccount = userAccount with { QuotaBytes = updateUserRequest.QuotaBytes, IsDisabled = updateUserRequest.IsDisabled };
            await userStore.UpdateSettingsAsync(userAccount, cancellationToken);
            var storageUsage = await filyStores.Metadata.GetStorageUsageAsync([userId], timeProvider.GetUtcNow(), cancellationToken);
            return Results.Ok(ToAdminUser(userAccount, quotaPolicy, storageUsage.GetValueOrDefault(userId)?.TotalBytes ?? 0));
        });
    }

    private static AdminUser ToAdminUser(UserAccount userAccount, QuotaPolicy quotaPolicy, long usedBytes)
    {
        return new AdminUser(
            userAccount.Id,
            userAccount.Name,
            userAccount.Email,
            userAccount.Groups,
            userAccount.IsAdmin,
            userAccount.IsDisabled,
            userAccount.QuotaBytes,
            quotaPolicy.GetQuotaBytes(userAccount),
            usedBytes,
            userAccount.Created);
    }
}
