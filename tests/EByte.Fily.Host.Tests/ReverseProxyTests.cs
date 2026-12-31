using System.Net;
using System.Net.Http.Json;
using EByte.Fily.Host.Hosting;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of running behind a reverse proxy that ends TLS.</summary>
public sealed class ReverseProxyTests
{
    /// <summary>With <c>Fily:Url</c> on https, a request the proxy sends over plain HTTP gets Secure cookies.</summary>
    /// <param name="url">The URL setting, empty for none.</param>
    /// <param name="secure">Whether the cookie must be Secure.</param>
    [Theory]
    [InlineData("", false)]
    [InlineData("https://files.example.com", true)]
    public async Task UrlMakesCookiesSecure(string url, bool secure)
    {
        using var filyTestServer = new FilyTestServer { ExtraSettings = new Dictionary<string, string> { [ReverseProxyWebApplicationExtensions.UrlKey] = url } };
        using var ada = filyTestServer.CreateClient();
        using var visitor = filyTestServer.CreateClient();
        visitor.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "1");
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Private");
        using var setLink = await ada.PutAsJsonAsync($"/api/ebyte.fily.files/{folder.Id}/link", new { expires = (DateTimeOffset?)null, passwordRequired = true, password = "correct-horse" });
        var link = (await setLink.Content.ReadFromJsonAsync<ShareLinkResponse>())!;

        using var unlock = await visitor.PostAsJsonAsync($"{link.Api}/unlock", new { password = "correct-horse" });

        Assert.Equal(HttpStatusCode.NoContent, unlock.StatusCode);
        var cookie = Assert.Single(unlock.Headers.GetValues("Set-Cookie"));
        Assert.Equal(secure, cookie.Contains("; secure", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Forwarded headers count only from trusted proxies; along a chain of them the client is the
    /// first address that is not trusted, so a client cannot claim another address.
    /// </summary>
    /// <param name="trustedProxies">The <c>Fily:TrustedProxies</c> setting.</param>
    /// <param name="forwardedFor">The <c>X-Forwarded-For</c> header that reaches Fily.</param>
    /// <param name="expectedClient">The client address Fily must see.</param>
    /// <param name="expectedScheme">The scheme Fily must see.</param>
    [Theory]
    [InlineData("", "203.0.113.7", "10.1.2.3", "http")]
    [InlineData("10.0.0.0/8", "203.0.113.7", "203.0.113.7", "https")]
    [InlineData("10.0.0.0/8, 192.0.2.1", "198.51.100.1, 203.0.113.7, 192.0.2.1", "203.0.113.7", "https")]
    [InlineData("192.168.0.0/16", "203.0.113.7", "10.1.2.3", "http")]
    public async Task TrustsForwardedHeadersOnlyFromTrustedProxies(string trustedProxies, string forwardedFor, string expectedClient, string expectedScheme)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [ReverseProxyWebApplicationExtensions.TrustedProxiesKey] = trustedProxies })
            .Build();
        var forwardedHeadersOptions = ReverseProxyWebApplicationExtensions.CreateForwardedHeadersOptions(configuration);
        var forwardedHeadersMiddleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance, Options.Create(forwardedHeadersOptions));
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse("10.1.2.3");
        httpContext.Request.Scheme = "http";
        httpContext.Request.Host = new HostString("fily:8080");
        httpContext.Request.Headers["X-Forwarded-For"] = forwardedFor;
        httpContext.Request.Headers["X-Forwarded-Proto"] = string.Join(", ", forwardedFor.Split(',').Select(_ => "https"));
        httpContext.Request.Headers["X-Forwarded-Host"] = "files.example.com";

        await forwardedHeadersMiddleware.Invoke(httpContext);

        Assert.Equal(IPAddress.Parse(expectedClient), httpContext.Connection.RemoteIpAddress);
        Assert.Equal(expectedScheme, httpContext.Request.Scheme);
        Assert.Equal(expectedScheme == "https" ? "files.example.com" : "fily:8080", httpContext.Request.Host.Value);
    }

    /// <summary>Wrong settings stop Fily at start with a message that names them.</summary>
    /// <param name="key">The setting.</param>
    /// <param name="value">Its wrong value.</param>
    [Theory]
    [InlineData("Fily:TrustedProxies", "10.0.0.0/8, ingress")]
    [InlineData("Fily:Url", "files.example.com")]
    [InlineData("Fily:Url", "https://example.com/files")]
    public void RejectsWrongSettings(string key, string value)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [key] = value }).Build();

        var invalidOperationException = Assert.Throws<InvalidOperationException>(() =>
        {
            ReverseProxyWebApplicationExtensions.CreateForwardedHeadersOptions(configuration);
            ReverseProxyWebApplicationExtensions.ReadPublicUrl(configuration);
        });
        Assert.Contains(key, invalidOperationException.Message, StringComparison.Ordinal);
    }
}
