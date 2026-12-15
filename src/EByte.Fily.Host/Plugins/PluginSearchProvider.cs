using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Search;

namespace EByte.Fily.Host.Plugins;

/// <summary>Lets admins find installed plug-ins by name, key, author or description; a result opens the Plug-ins page filtered to it.</summary>
internal sealed class PluginSearchProvider : ISearchProvider
{
    private const string PlugIcon = "M9 3v4M15 3v4M7 7h10v4a5 5 0 0 1-10 0zM12 16v5";

    private readonly PluginManager _pluginManager;

    /// <summary>Creates the provider.</summary>
    /// <param name="pluginManager">Reads the installed plug-ins.</param>
    public PluginSearchProvider(PluginManager pluginManager)
    {
        _pluginManager = pluginManager;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<SearchResult>> SearchAsync(string text, UserAccount userAccount, int limit, CancellationToken cancellationToken)
    {
        if (!userAccount.IsAdmin)
        {
            return Task.FromResult<IReadOnlyList<SearchResult>>([]);
        }

        // shortcut: reads the plug-in folders on every admin search, fine for tens of plug-ins; cache if a store brings hundreds.
        IReadOnlyList<SearchResult> results = _pluginManager.Inspect()
            .Where(p => new[] { p.DisplayName, p.Key, p.Authors, p.Description }.Any(t => t?.Contains(text, StringComparison.OrdinalIgnoreCase) == true))
            .OrderBy(p => p.DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .Select(p => new SearchResult("plugin", p.Id.ToString(), p.DisplayName, "Plug-ins", PlugIcon, $"/admin/plugins?q={Uri.EscapeDataString(p.DisplayName)}"))
            .ToList();
        return Task.FromResult(results);
    }
}
