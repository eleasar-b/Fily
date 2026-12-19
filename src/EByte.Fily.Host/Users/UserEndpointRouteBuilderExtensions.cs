using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Host.Hosting;

namespace EByte.Fily.Host.Users;

/// <summary>Maps the directory of people and groups to give access to.</summary>
internal static class UserEndpointRouteBuilderExtensions
{
    private const int DirectoryLimit = 10;

    /// <summary>Maps <c>GET /api/directory?query=</c>, people and groups to give access to.</summary>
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
    }
}
