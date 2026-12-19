using System.Net;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Host.Tests.Fakes;
using EByte.Splicer;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the OpenID Connect plug-in, loaded by Splicer from <c>artifacts/plugins</c>.</summary>
public sealed class OidcPluginTests : IDisposable
{
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>
    /// A page without a session redirects to the identity provider: authorization code flow with PKCE,
    /// the code returned in the query, and correlation cookies that work over plain HTTP.
    /// </summary>
    [Fact]
    public async Task RedirectsToTheIdentityProvider()
    {
        await using var fakeOidcServer = await FakeOidcServer.StartAsync();
        await using var filyTestServer = Server(fakeOidcServer);
        using var httpClient = AnonymousClient(filyTestServer);

        using var httpResponseMessage = await httpClient.GetAsync("/files");

        Assert.Equal(HttpStatusCode.Redirect, httpResponseMessage.StatusCode);
        var location = httpResponseMessage.Headers.Location!;
        Assert.StartsWith(fakeOidcServer.Authority + "/authorize?", location.ToString(), StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.Equal("fily", query["client_id"]);
        Assert.Equal("code", query["response_type"]);
        Assert.False(query.ContainsKey("response_mode")); // the default for code: the query, not form_post
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal("http://localhost/signin-oidc", query["redirect_uri"]);
        Assert.Contains("email", query["scope"].ToString().Split(' '));
        Assert.Contains("offline_access", query["scope"].ToString().Split(' '));
        var cookies = httpResponseMessage.Headers.GetValues("Set-Cookie").ToList();
        Assert.Contains(cookies, c => c.StartsWith(".AspNetCore.Correlation.", StringComparison.Ordinal) && c.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// A session check uses the refresh token: valid sessions get the new tokens, a session the
    /// identity provider ended is invalid, and an identity provider that is down ends no session.
    /// </summary>
    /// <param name="refreshToken">The session's refresh token.</param>
    /// <param name="expectedValid">Whether the session is still valid.</param>
    /// <param name="expectedRefreshToken">The session's refresh token afterwards.</param>
    [Theory]
    [InlineData(FakeOidcServer.ValidRefreshToken, true, FakeOidcServer.NewRefreshToken)]
    [InlineData(FakeOidcServer.RevokedRefreshToken, false, FakeOidcServer.RevokedRefreshToken)]
    [InlineData("unknown", true, "unknown")]
    public async Task ChecksSessionsWithTheRefreshToken(string refreshToken, bool expectedValid, string expectedRefreshToken)
    {
        await using var fakeOidcServer = await FakeOidcServer.StartAsync();
        await using var filyTestServer = Server(fakeOidcServer);
        filyTestServer.CreateClient().Dispose();
        var signInProvider = filyTestServer.Services.GetRequiredService<PluginHost>().GetService<ISignInProvider>()!;
        var authenticationProperties = new AuthenticationProperties();
        authenticationProperties.StoreTokens([new AuthenticationToken { Name = "id_token", Value = "old-id" }, new AuthenticationToken { Name = "refresh_token", Value = refreshToken }]);

        var valid = await signInProvider.RevalidateAsync(new DefaultHttpContext(), authenticationProperties);

        Assert.Equal(expectedValid, valid);
        Assert.Equal(expectedRefreshToken, authenticationProperties.GetTokenValue("refresh_token"));
        Assert.Equal(refreshToken == FakeOidcServer.ValidRefreshToken ? FakeOidcServer.NewIdToken : "old-id", authenticationProperties.GetTokenValue("id_token"));
    }

    /// <summary>The account page comes from the setting; only an absolute http or https address counts.</summary>
    /// <param name="setting">The setting's value.</param>
    /// <param name="expected">The account page the provider reports.</param>
    [Theory]
    [InlineData("https://login.example.com/realms/main/account", "https://login.example.com/realms/main/account")]
    [InlineData("", null)]
    [InlineData("account", null)]
    [InlineData("javascript:alert(1)", null)]
    public async Task ReportsTheAccountPage(string setting, string? expected)
    {
        await using var fakeOidcServer = await FakeOidcServer.StartAsync();
        await using var filyTestServer = Server(fakeOidcServer, new Dictionary<string, string> { ["Fily:Oidc:AccountPageUrl"] = setting });
        filyTestServer.CreateClient().Dispose();
        var signInProvider = filyTestServer.Services.GetRequiredService<PluginHost>().GetService<ISignInProvider>()!;

        Assert.Equal(expected, signInProvider.AccountPageUrl?.ToString());
    }

    /// <summary>
    /// Signing out revokes the refresh token, which ends the offline session at the identity
    /// provider, and goes on to the identity provider's sign-out page.
    /// </summary>
    [Fact]
    public async Task RevokesTheRefreshTokenAtSignOut()
    {
        await using var fakeOidcServer = await FakeOidcServer.StartAsync();
        await using var filyTestServer = Server(fakeOidcServer);
        filyTestServer.CreateClient().Dispose();
        var signInProvider = filyTestServer.Services.GetRequiredService<PluginHost>().GetService<ISignInProvider>()!;
        using var serviceScope = filyTestServer.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = serviceScope.ServiceProvider };
        httpContext.Request.Scheme = "http";
        httpContext.Request.Host = new HostString("localhost");
        var authenticationProperties = new AuthenticationProperties { RedirectUri = "/" };
        authenticationProperties.StoreTokens([new AuthenticationToken { Name = "refresh_token", Value = "to-revoke" }]);

        await signInProvider.SignOutAsync(httpContext, authenticationProperties);

        Assert.Equal(["to-revoke"], fakeOidcServer.RevokedTokens);
        Assert.Equal(StatusCodes.Status302Found, httpContext.Response.StatusCode);
        Assert.StartsWith(fakeOidcServer.Authority + "/logout", httpContext.Response.Headers.Location.ToString(), StringComparison.Ordinal);
    }

    /// <summary>The plug-in stops the pod at start when the identity provider is not configured.</summary>
    [Fact]
    public async Task RefusesToStartWithoutConfiguration()
    {
        // Empty values hide the settings of appsettings.Development.json, the test server's environment.
        var settings = new Dictionary<string, string> { ["Fily:Oidc:Authority"] = "", ["Fily:Oidc:ClientId"] = "" };
        await using var filyTestServer = new FilyTestServer(TestPlugins.CopyTo(_workDirectory, TestPlugins.Oidc), settings, true, true)
        {
            FakeSignIn = false,
        };

        var exception = Assert.ThrowsAny<Exception>(() => filyTestServer.CreateClient());

        Assert.Contains("ClientId", exception.ToString(), StringComparison.Ordinal);
    }

    /// <summary>The plug-in can be unloaded completely after it handled a sign-in.</summary>
    [Fact]
    public async Task UnloadsAfterUse()
    {
        await using var fakeOidcServer = await FakeOidcServer.StartAsync();
        await using var filyTestServer = Server(fakeOidcServer);
        using var httpClient = AnonymousClient(filyTestServer);
        using (var httpResponseMessage = await httpClient.GetAsync("/files"))
        {
            Assert.Equal(HttpStatusCode.Redirect, httpResponseMessage.StatusCode);
        }

        // Leave the stack frames of the last request, which the test server ran on this thread.
        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("Fily.Oidc");

        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static HttpClient AnonymousClient(FilyTestServer filyTestServer)
    {
        var httpClient = filyTestServer.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        httpClient.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "true");
        return httpClient;
    }

    private FilyTestServer Server(FakeOidcServer fakeOidcServer, Dictionary<string, string>? extraSettings = null)
    {
        var settings = new Dictionary<string, string>(extraSettings ?? [])
        {
            ["Fily:Oidc:Authority"] = fakeOidcServer.Authority,
            ["Fily:Oidc:ClientId"] = "fily",
            ["Fily:Oidc:ClientSecret"] = "secret",
            ["Fily:Oidc:RequireHttpsMetadata"] = "false",
        };
        return new FilyTestServer(TestPlugins.CopyTo(_workDirectory, TestPlugins.Oidc), settings, true, true) { FakeSignIn = false };
    }
}
