using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>
/// An OpenID Connect server that only publishes its discovery document and an empty key set, on a
/// free local port: enough for the handler to build the redirect to the sign-in page.
/// </summary>
internal sealed class FakeOidcServer : IAsyncDisposable
{
    private readonly WebApplication _webApplication;

    private FakeOidcServer(WebApplication webApplication, string authority)
    {
        _webApplication = webApplication;
        Authority = authority;
    }

    /// <summary>Gets the server's issuer URL.</summary>
    public string Authority { get; }

    /// <summary>Starts a server.</summary>
    /// <returns>The running server.</returns>
    public static async Task<FakeOidcServer> StartAsync()
    {
        var webApplicationBuilder = WebApplication.CreateSlimBuilder();
        webApplicationBuilder.WebHost.UseUrls("http://127.0.0.1:0");
        var webApplication = webApplicationBuilder.Build();
        webApplication.MapGet("/.well-known/openid-configuration", (HttpContext httpContext) =>
        {
            var authority = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}";
            return Results.Json(new Dictionary<string, object>
            {
                ["issuer"] = authority,
                ["authorization_endpoint"] = authority + "/authorize",
                ["token_endpoint"] = authority + "/token",
                ["end_session_endpoint"] = authority + "/logout",
                ["jwks_uri"] = authority + "/jwks",
            });
        });
        webApplication.MapGet("/jwks", () =>
        {
            return Results.Json(new { keys = Array.Empty<object>() });
        });
        await webApplication.StartAsync();
        var address = webApplication.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.First();
        return new FakeOidcServer(webApplication, address);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _webApplication.DisposeAsync();
    }
}
