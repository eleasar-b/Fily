using EByte.Splicer;
using EByte.Splicer.AspNetCore;

namespace EByte.Fily.Host.Hosting;

/// <summary>Serves the web UI shell and tells it which plug-in frontends to load.</summary>
internal static class ShellEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps <c>/api/shell/apps</c>, the frontend entry modules of the loaded plug-ins, and sends every
    /// other path outside <c>/api</c> to the shell's <c>index.html</c>, so the shell can route it. Share
    /// links (<c>/s/{token}</c>) get <c>share.html</c> instead, without sign-in.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapShell(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/shell/apps", (PluginHost pluginHost) =>
        {
            return pluginHost.Plugins
                .Where(p => p.FrontendEntry is not null)
                .Select(p => new ShellApp(p.Key, p.DisplayName, $"/apps/{p.Key.ToLowerInvariant()}/{p.FrontendEntry}"));
        });

        // Unknown API paths stay 404 instead of getting the shell's page.
        endpoints.Map("/api/{**path}", () => Results.NotFound());
        endpoints.MapFallbackToFile("/s/{token}", "share.html").AllowAnonymous();
        endpoints.MapFallbackToFile("index.html");
    }
}
