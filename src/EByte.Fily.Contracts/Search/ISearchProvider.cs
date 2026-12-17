using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Search;

/// <summary>
/// A source of results for Fily's search (<c>GET /api/search</c>), which the web UI's search field and
/// other clients use. Any plug-in may register one or more; the host asks all of them and lists their
/// results one after the other, in plug-in load order.
/// </summary>
[FilyRole("Fily.Search", "Search", RoleCardinality.Any, Description = "Adds results to the search in the top bar.")]
public interface ISearchProvider
{
    /// <summary>Returns what matches a text, among what the person may see. Results the person may not see must never be returned.</summary>
    /// <param name="text">The text the person typed, trimmed; never empty.</param>
    /// <param name="userAccount">The person who searches.</param>
    /// <param name="limit">The most results to return.</param>
    /// <param name="cancellationToken">Cancels the search, such as when the person types on.</param>
    /// <returns>The results, best first.</returns>
    Task<IReadOnlyList<SearchResult>> SearchAsync(string text, UserAccount userAccount, int limit, CancellationToken cancellationToken);
}
