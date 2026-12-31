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
    [InlineData("GET", "/api/ebyte.fily.files/folders/root")]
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

        var currentUser = await httpClient.GetFromJsonAsync<CurrentUserResponse>("/api/me");

        Assert.NotEqual(Guid.Empty, currentUser!.Id);
        Assert.Equal(("Ada Lovelace", "ada@example.com", false), (currentUser.Name, currentUser.Email, currentUser.IsAdmin));
        Assert.Null(currentUser.QuotaBytes);
        Assert.Null(currentUser.AccountPageUrl);
    }

    /// <summary>
    /// <c>/api/me</c> also returns what My account shows: groups, quota, the storage split, the
    /// person's sessions with this one marked, and the identity provider's account page.
    /// </summary>
    [Fact]
    public async Task ReturnsWhatMyAccountShows()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider, DefaultQuotaBytes = 1000 };
        filyTestServer.SignInProvider.AccountPageUrl = new Uri("https://id.example.org/account");
        using var httpClient = AnonymousClient(filyTestServer);
        await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);

        var currentUser = await httpClient.GetFromJsonAsync<CurrentUserResponse>("/api/me");

        Assert.Equal(1000, currentUser!.QuotaBytes);
        Assert.Equal(0, currentUser.Storage.TotalBytes);
        var session = Assert.Single(currentUser.Sessions);
        Assert.True(session.IsCurrent);
        Assert.Equal(manualTimeProvider.GetUtcNow(), session.Created);
        Assert.Equal(new Uri("https://id.example.org/account"), currentUser.AccountPageUrl);
        Assert.NotNull(currentUser.Groups);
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
    /// Sign-out hands the session's tokens to the provider, so it can revoke the refresh token at
    /// the identity provider.
    /// </summary>
    [Fact]
    public async Task SignOutHandsTheSessionTokensToTheProvider()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = AnonymousClient(filyTestServer);
        await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);

        using var httpResponseMessage = await httpClient.PostAsync("/auth/sign-out", null);

        Assert.Equal(FakeSignInProvider.SignOutUrl, httpResponseMessage.Headers.Location!.ToString());
        Assert.Equal(FakeSignInProvider.RefreshToken, filyTestServer.SignInProvider.SignedOutRefreshToken);
    }

    /// <summary>
    /// While a session is used, the host asks the identity provider about it every 15 minutes, and
    /// the session lasts as long as the identity provider agrees, beyond a day if need be.
    /// </summary>
    [Fact]
    public async Task SessionLastsWhileTheIdentityProviderAgrees()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = AnonymousClient(filyTestServer);
        await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);

        manualTimeProvider.Advance(TimeSpan.FromMinutes(10));
        using (var httpResponseMessage = await httpClient.GetAsync("/api/me"))
        {
            Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        }

        Assert.Equal(0, filyTestServer.SignInProvider.Revalidations);

        // A request every 5 hours keeps the 8-hour cookie alive for 30 hours; each one checks the session.
        for (var hours = 5; hours <= 30; hours += 5)
        {
            manualTimeProvider.Advance(TimeSpan.FromHours(5));
            using var httpResponseMessage = await httpClient.GetAsync("/api/me");
            Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        }

        Assert.Equal(6, filyTestServer.SignInProvider.Revalidations);
    }

    /// <summary>
    /// The shell's heartbeat checks the session sooner than other requests do, so while the web UI
    /// is open the check never runs in a request the person waits for.
    /// </summary>
    [Fact]
    public async Task HeartbeatChecksBeforeOtherRequests()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = AnonymousClient(filyTestServer);
        await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);

        manualTimeProvider.Advance(TimeSpan.FromMinutes(11));
        using (var httpResponseMessage = await httpClient.GetAsync("/api/me"))
        {
            Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        }

        Assert.Equal(0, filyTestServer.SignInProvider.Revalidations);
        using (var httpResponseMessage = await httpClient.GetAsync("/api/session/heartbeat"))
        {
            Assert.Equal(HttpStatusCode.NoContent, httpResponseMessage.StatusCode);
        }

        Assert.Equal(1, filyTestServer.SignInProvider.Revalidations);
    }

    /// <summary>A session the identity provider has ended stops working at the next check.</summary>
    [Fact]
    public async Task SessionEndsWhenTheIdentityProviderEndsIt()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = AnonymousClient(filyTestServer);
        await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);

        filyTestServer.SignInProvider.SessionsValid = false;
        manualTimeProvider.Advance(TimeSpan.FromMinutes(16));
        using var firstResponse = await httpClient.GetAsync("/api/me");
        filyTestServer.SignInProvider.SessionsValid = true;
        using var secondResponse = await httpClient.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, secondResponse.StatusCode);
    }

    /// <summary>Signing out removes the session's record, so My account no longer lists it.</summary>
    [Fact]
    public async Task SignOutRemovesTheSessionRecord()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = AnonymousClient(filyTestServer);
        await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);
        var currentUser = await httpClient.GetFromJsonAsync<CurrentUserResponse>("/api/me");
        Assert.Single(await filyTestServer.UserStore.GetSessionsAsync(currentUser!.Id, CancellationToken.None));

        using var httpResponseMessage = await httpClient.PostAsync("/auth/sign-out", null);

        Assert.Equal(FakeSignInProvider.SignOutUrl, httpResponseMessage.Headers.Location!.ToString());
        Assert.Empty(await filyTestServer.UserStore.GetSessionsAsync(currentUser.Id, CancellationToken.None));
    }

    /// <summary>A session the identity provider has ended loses its record at the check.</summary>
    [Fact]
    public async Task SessionEndedByTheIdentityProviderLosesItsRecord()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = AnonymousClient(filyTestServer);
        await httpClient.GetStringAsync(FakeSignInProvider.CallbackPath);
        var currentUser = await httpClient.GetFromJsonAsync<CurrentUserResponse>("/api/me");
        Assert.Single(await filyTestServer.UserStore.GetSessionsAsync(currentUser!.Id, CancellationToken.None));

        filyTestServer.SignInProvider.SessionsValid = false;
        manualTimeProvider.Advance(TimeSpan.FromMinutes(16));
        using var httpResponseMessage = await httpClient.GetAsync("/api/me");

        Assert.Equal(HttpStatusCode.Unauthorized, httpResponseMessage.StatusCode);
        Assert.Empty(await filyTestServer.UserStore.GetSessionsAsync(currentUser.Id, CancellationToken.None));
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

    /// <summary>
    /// A person ends the session of another browser from My account: that browser's next request is
    /// signed out at once, the own one stays, and a session that is not the person's is not found.
    /// </summary>
    [Fact]
    public async Task EndsAnotherSessionOfThePerson()
    {
        await using var filyTestServer = new FilyTestServer();
        using var laptop = AnonymousClient(filyTestServer);
        using var phone = AnonymousClient(filyTestServer);
        await laptop.GetStringAsync(FakeSignInProvider.CallbackPath);
        await phone.GetStringAsync(FakeSignInProvider.CallbackPath);
        var phoneSession = Assert.Single((await phone.GetFromJsonAsync<CurrentUserResponse>("/api/me"))!.Sessions, s => s.IsCurrent);
        var sessions = (await laptop.GetFromJsonAsync<CurrentUserResponse>("/api/me"))!.Sessions;

        using var deleteResponse = await laptop.DeleteAsync($"/api/me/sessions/{phoneSession.Id}");
        using var phoneResponse = await phone.GetAsync("/api/me");
        using var laptopResponse = await laptop.GetAsync("/api/me");
        using var unknownResponse = await laptop.DeleteAsync($"/api/me/sessions/{Guid.NewGuid()}");

        Assert.Equal(2, sessions.Length);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, phoneResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, laptopResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
    }

    private static HttpClient AnonymousClient(FilyTestServer filyTestServer)
    {
        var httpClient = filyTestServer.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        httpClient.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "true");
        return httpClient;
    }
}
