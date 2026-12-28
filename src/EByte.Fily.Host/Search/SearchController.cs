using System.Runtime.CompilerServices;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Problems;
using EByte.Fily.Contracts.Search;
using EByte.Fily.Host.Problems;
using EByte.Splicer;
using Microsoft.AspNetCore.Mvc;

namespace EByte.Fily.Host.Search;

/// <summary>The search, which asks every <see cref="ISearchProvider"/> that plug-ins register.</summary>
/// <param name="pluginHost">The plug-in host, for the plug-ins' providers.</param>
/// <param name="logger">Logs providers that fail.</param>
[ApiController]
// One section for the host in the API documentation, next to one per plug-in controller.
[Tags("Fily")]
internal sealed class SearchController(PluginHost pluginHost, ILogger<SearchController> logger) : ControllerBase
{
    /// <summary>The most results each provider returns.</summary>
    public const int LimitPerProvider = 50;

    private const int MaxTextLength = 255;

    /// <summary>
    /// Returns the results of every search provider for the signed-in person, provider after provider in
    /// plug-in load order.
    /// </summary>
    /// <param name="q">The text to search for.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The results; 400 for an empty or too long text.</returns>
    [HttpGet("/api/search")]
    [ProducesProblems(typeof(HostProblems), nameof(HostProblems.SearchTextLength))]
    public async Task<ActionResult<List<SearchResult>>> Search(string? q, CancellationToken cancellationToken)
    {
        var text = q?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
        {
            throw new ProblemException(new FieldProblem("q", HostProblems.SearchTextLength, new ProblemParameter("max", MaxTextLength)));
        }

        var searchProviders = HttpContext.RequestServices.GetServices<ISearchProvider>().Concat(pluginHost.GetServices<ISearchProvider>()).ToList();
        var userAccount = HttpContext.GetUserAccount();
        var resultLists = await Task.WhenAll(searchProviders.Select(p => SearchAsync(p, text, userAccount, cancellationToken)));
        return resultLists.SelectMany(r => r).ToList();
    }

    // Holds a plug-in's provider only while the request runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private async Task<IReadOnlyList<SearchResult>> SearchAsync(ISearchProvider searchProvider, string text, UserAccount userAccount, CancellationToken cancellationToken)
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
