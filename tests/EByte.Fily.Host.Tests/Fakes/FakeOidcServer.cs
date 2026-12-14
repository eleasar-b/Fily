using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>
/// An OpenID Connect server on a free local port that publishes its discovery document and an empty
/// key set, and answers refresh token requests: enough for the redirect to the sign-in page and for
/// session checks. Other refresh tokens get 503, as from an identity provider that is down.
/// </summary>
internal sealed class FakeOidcServer : IAsyncDisposable
{
    private readonly WebApplication _webApplication;

    private FakeOidcServer(WebApplication webApplication, string authority)
    {
        _webApplication = webApplication;
        Authority = authority;
    }

    /// <summary>A refresh token the server accepts.</summary>
    public const string ValidRefreshToken = "valid";

    /// <summary>A refresh token of a session the server has ended.</summary>
    public const string RevokedRefreshToken = "revoked";

    /// <summary>The refresh token the server returns for <see cref="ValidRefreshToken"/>.</summary>
    public const string NewRefreshToken = "new-refresh";

    /// <summary>The id token the server returns for <see cref="ValidRefreshToken"/>.</summary>
    public const string NewIdToken = "new-id";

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
        webApplication.MapPost("/token", async (HttpContext httpContext) =>
        {
            var form = await httpContext.Request.ReadFormAsync();
            return form["refresh_token"].ToString() switch
            {
                ValidRefreshToken => Results.Json(new { access_token = "access", refresh_token = NewRefreshToken, id_token = NewIdToken, token_type = "Bearer" }),
                RevokedRefreshToken => Results.Json(new { error = "invalid_grant", error_description = "Session not active" }, statusCode: StatusCodes.Status400BadRequest),
                _ => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
            };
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
