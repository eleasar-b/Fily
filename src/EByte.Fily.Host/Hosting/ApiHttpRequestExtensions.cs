namespace EByte.Fily.Host.Hosting;

/// <summary>Tells API requests from page requests.</summary>
internal static class ApiHttpRequestExtensions
{
    /// <summary>Returns whether a request is for the API, whose clients expect JSON instead of a page or a redirect.</summary>
    /// <param name="httpRequest">The request.</param>
    /// <returns><see langword="true"/> below <c>/api</c>.</returns>
    public static bool IsApiRequest(this HttpRequest httpRequest)
    {
        return httpRequest.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
    }
}
