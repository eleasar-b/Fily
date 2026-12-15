using System.Runtime.CompilerServices;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Search;
using EByte.Splicer;

namespace EByte.Fily.Host.Search;

/// <summary>Maps the search, which asks every <see cref="ISearchProvider"/> that plug-ins register.</summary>
internal static class SearchEndpointRouteBuilderExtensions
{
    /// <summary>The most results each provider returns.</summary>
    public const int LimitPerProvider = 50;

    private const int MaxTextLength = 255;

    /// <summary>
    /// Maps <c>GET /api/search?q=</c>: the results of every search provider for the signed-in person, provider
    /// after provider in plug-in load order; 400 for an empty or too long text.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapSearch(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/search", async (string? q, HttpContext httpContext, PluginHost pluginHost, ILoggerFactory loggerFactory, CancellationToken cancellationToken) =>
        {
            var text = q?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
            {
                return Results.Problem($"Search for 1 to {MaxTextLength} characters.", statusCode: StatusCodes.Status400BadRequest);
            }

            var searchProviders = httpContext.RequestServices.GetServices<ISearchProvider>().Concat(pluginHost.GetServices<ISearchProvider>()).ToList();
            var logger = loggerFactory.CreateLogger(typeof(SearchEndpointRouteBuilderExtensions));
            var userAccount = httpContext.GetUserAccount();
            var resultLists = await Task.WhenAll(searchProviders.Select(p => SearchAsync(p, text, userAccount, logger, cancellationToken)));
            return Results.Ok(resultLists.SelectMany(r => r).ToList());
        });
    }

    // Holds a plug-in's provider only while the request runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<IReadOnlyList<SearchResult>> SearchAsync(ISearchProvider searchProvider, string text, UserAccount userAccount, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            var searchResults = await searchProvider.SearchAsync(text, userAccount, LimitPerProvider, cancellationToken);
            return searchResults.Count > LimitPerProvider ? [.. searchResults.Take(LimitPerProvider)] : searchResults;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // One failing plug-in must not take the others' results down.
            SearchLog.ProviderFailed(logger, searchProvider.GetType().Name, ex);
            return [];
        }
    }
}
