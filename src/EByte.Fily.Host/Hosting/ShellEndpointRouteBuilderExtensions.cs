namespace EByte.Fily.Host.Hosting;

/// <summary>Serves the web UI shell's pages.</summary>
internal static class ShellEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Sends every path outside <c>/api</c> to the shell's <c>index.html</c>, so the shell can route it.
    /// Share links (<c>/s/{token}</c>) get <c>share.html</c> instead, without sign-in.
    /// </summary>
    /// <param name="endpoints">The application's endpoint route builder.</param>
    public static void MapShell(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapFallbackToFile("/s/{token}", "share.html").AllowAnonymous();
        endpoints.MapFallbackToFile("index.html");
    }
}
