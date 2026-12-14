using System.Net;
using System.Net.Http.Json;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of sign-in: what needs a session, and how the host uses the sign-in provider.</summary>
public sealed class IdentityTests
{
    /// <summary>The API and the tus endpoint answer 401 without a session, instead of redirecting.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The requested path.</param>
    [Theory]
    [InlineData("GET", "/api/files/folders/root")]
    [InlineData("GET", "/api/shell/apps")]
    [InlineData("GET", "/api/me")]
    [InlineData("POST", "/api/uploads")]
    [InlineData("GET", "/api/unknown")]
    public async Task ApiNeedsASession(string method, string path)
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = AnonymousClient(filyTestServer);

        using var httpResponseMessage = await httpClient.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, httpResponseMessage.StatusCode);
    }

    /// <summary>A page without a session goes to the sign-in provider, which brings the person back to it.</summary>
    [Fact]
    public async Task PagesSendPeopleToSignIn()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = AnonymousClient(filyTestServer);

        using var httpResponseMessage = await httpClient.GetAsync("/files/123?view=list");

        Assert.Equal(HttpStatusCode.Redirect, httpResponseMessage.StatusCode);
        Assert.Equal(FakeSignInProvider.SignInUrl + "?returnUrl=" + Uri.EscapeDataString("/files/123?view=list"), httpResponseMessage.Headers.Location!.ToString());
    }

    /// <summary>The sign-in provider sees requests before anything else, so it can answer its callbacks without a session.</summary>
    [Fact]
    public async Task SignInProviderAnswersItsCallbacks()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = AnonymousClient(filyTestServer);

        var body = await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);

        Assert.Equal("callback", body);
    }

    /// <summary>The shell's own files are public, so the browser can load them on any page.</summary>
    [Fact]
    public async Task ShellFilesArePublic()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = AnonymousClient(filyTestServer);

        using var httpResponseMessage = await httpClient.GetAsync("/shell/shell.js");

        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
    }

    /// <summary><c>/api/me</c> returns the signed-in person's account, created from the session's claims.</summary>
    [Fact]
    public async Task ReturnsTheSignedInPerson()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();

        var currentUser = await httpClient.GetFromJsonAsync<CurrentUserDto>("/api/me");

        Assert.NotEqual(Guid.Empty, currentUser!.Id);
        Assert.Equal(new CurrentUserDto(currentUser.Id, TestAuthenticationHandler.Subject, "Ada Lovelace", "ada@example.com", false), currentUser);
    }

    /// <summary>Signing out ends the session cookie and goes to the provider's sign-out.</summary>
    [Fact]
    public async Task SignOutEndsTheSession()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var httpResponseMessage = await httpClient.PostAsync("/auth/sign-out", null);

        Assert.Equal(HttpStatusCode.Redirect, httpResponseMessage.StatusCode);
        Assert.Equal(FakeSignInProvider.SignOutUrl, httpResponseMessage.Headers.Location!.ToString());
        Assert.Contains(httpResponseMessage.Headers.GetValues("Set-Cookie"), c => c.StartsWith("fily_session=;", StringComparison.Ordinal));
    }

    /// <summary>
    /// A session ends 24 hours after sign-in even while it is in use, although every request renews
    /// its cookie, so access revoked at the identity provider does not last forever.
    /// </summary>
    [Fact]
    public async Task SessionEndsADayAfterSignIn()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = AnonymousClient(filyTestServer);
        await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);

        // Every 5 hours a request renews the 8-hour cookie, up to 20 hours after sign-in.
        for (var hours = 5; hours <= 20; hours += 5)
        {
            manualTimeProvider.Advance(TimeSpan.FromHours(5));
            using var activeResponse = await httpClient.GetAsync("/api/me");
            Assert.Equal(HttpStatusCode.OK, activeResponse.StatusCode);
        }

        manualTimeProvider.Advance(TimeSpan.FromHours(5));
        using var httpResponseMessage = await httpClient.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, httpResponseMessage.StatusCode);
    }

    /// <summary>
    /// Signing out works without a session, such as from a page left open until its session ended,
    /// instead of sending the browser through sign-in back to a sign-out it cannot reach.
    /// </summary>
    [Fact]
    public async Task SignsOutWithoutASession()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = AnonymousClient(filyTestServer);

        using var httpResponseMessage = await httpClient.PostAsync("/auth/sign-out", null);

        Assert.Equal(HttpStatusCode.Redirect, httpResponseMessage.StatusCode);
        Assert.Equal(FakeSignInProvider.SignOutUrl, httpResponseMessage.Headers.Location!.ToString());
    }

    /// <summary>Signing out needs a POST, so a link on another site cannot sign people out.</summary>
    [Fact]
    public async Task SignOutIsNoGet()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var httpResponseMessage = await httpClient.GetAsync("/auth/sign-out");

        Assert.NotEqual(FakeSignInProvider.SignOutUrl, httpResponseMessage.Headers.Location?.ToString());
    }

    private static HttpClient AnonymousClient(FilyTestServer filyTestServer)
    {
        var httpClient = filyTestServer.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        httpClient.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "true");
        return httpClient;
    }
}
