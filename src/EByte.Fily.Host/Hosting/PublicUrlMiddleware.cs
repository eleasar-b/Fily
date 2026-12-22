namespace EByte.Fily.Host.Hosting;

/// <summary>Sets every request's scheme and host to the configured public URL.</summary>
/// <param name="next">The rest of the pipeline.</param>
/// <param name="publicUrl">The public URL; only its scheme and host are used.</param>
internal sealed class PublicUrlMiddleware(RequestDelegate next, Uri publicUrl)
{
    private readonly HostString _host = HostString.FromUriComponent(publicUrl);

    /// <summary>Rewrites the scheme and host, then calls the rest of the pipeline.</summary>
    /// <param name="httpContext">The request's context.</param>
    /// <returns>A task that completes when the rest of the pipeline is done.</returns>
    public Task InvokeAsync(HttpContext httpContext)
    {
        httpContext.Request.Scheme = publicUrl.Scheme;
        httpContext.Request.Host = _host;
        return next(httpContext);
    }
}
