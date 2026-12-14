using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace EByte.Fily.Host.Hosting;

/// <summary>
/// Lets Fily run behind a reverse proxy that ends TLS, such as a Kubernetes ingress, Traefik or nginx,
/// so cookies get the Secure flag and sign-in builds its redirect URIs with the address people use.
/// </summary>
internal static class ReverseProxyWebApplicationExtensions
{
    /// <summary>The setting with the URL people open Fily at.</summary>
    public const string UrlKey = "Fily:Url";

    /// <summary>The setting with the proxies whose <c>X-Forwarded-*</c> headers Fily believes.</summary>
    public const string TrustedProxiesKey = "Fily:TrustedProxies";

    /// <summary>
    /// Takes the client's address, scheme and host from <c>X-Forwarded-For</c>, <c>X-Forwarded-Proto</c>
    /// and <c>X-Forwarded-Host</c> when the request comes from a trusted proxy (loopback and
    /// <see cref="TrustedProxiesKey"/>), then sets scheme and host from <see cref="UrlKey"/> if it is set.
    /// Call it before any other middleware.
    /// </summary>
    /// <param name="webApplication">The application.</param>
    public static void UseFilyReverseProxy(this WebApplication webApplication)
    {
        webApplication.UseForwardedHeaders(CreateForwardedHeadersOptions(webApplication.Configuration));
        var publicUrl = ReadPublicUrl(webApplication.Configuration);
        if (publicUrl is not null)
        {
            var host = HostString.FromUriComponent(publicUrl);
            webApplication.Use((httpContext, next) =>
            {
                httpContext.Request.Scheme = publicUrl.Scheme;
                httpContext.Request.Host = host;
                return next(httpContext);
            });
        }
    }

    /// <summary>Creates the forwarded headers options from <see cref="TrustedProxiesKey"/>.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The options: loopback is always trusted, as in ASP.NET Core's defaults.</returns>
    public static ForwardedHeadersOptions CreateForwardedHeadersOptions(IConfiguration configuration)
    {
        var forwardedHeadersOptions = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
            // Follow a chain of trusted proxies (CDN, then ingress) back to the first address that is not one.
            ForwardLimit = null,
        };
        foreach (var entry in ReadList(configuration.GetSection(TrustedProxiesKey)))
        {
            if (System.Net.IPNetwork.TryParse(entry, out var ipNetwork))
            {
                forwardedHeadersOptions.KnownIPNetworks.Add(ipNetwork);
            }
            else if (IPAddress.TryParse(entry, out var ipAddress))
            {
                forwardedHeadersOptions.KnownProxies.Add(ipAddress);
            }
            else
            {
                throw new InvalidOperationException(
                    $"{TrustedProxiesKey} holds '{entry}', which is neither an IP address nor a network such as 10.0.0.0/8.");
            }
        }

        return forwardedHeadersOptions;
    }

    /// <summary>Reads <see cref="UrlKey"/>.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The URL, or <see langword="null"/> when it is not set.</returns>
    public static Uri? ReadPublicUrl(IConfiguration configuration)
    {
        var value = configuration[UrlKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var publicUrl) || (publicUrl.Scheme != Uri.UriSchemeHttps && publicUrl.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException($"{UrlKey} must be an http or https URL such as https://files.example.com, not '{value}'.");
        }

        if (publicUrl.AbsolutePath != "/" || publicUrl.Query.Length > 0 || publicUrl.Fragment.Length > 0)
        {
            throw new InvalidOperationException($"{UrlKey} must not have a path: Fily runs at the root of its host, not under '{publicUrl.AbsolutePath}'.");
        }

        return publicUrl;
    }

    private static IEnumerable<string> ReadList(IConfigurationSection configurationSection)
    {
        // A comma-separated value is easiest in a single environment variable (docker run -e); arrays work too.
        var values = configurationSection.Value is { } value ? [value] : configurationSection.GetChildren().Select(child => child.Value ?? string.Empty);
        return values.SelectMany(item => item.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
