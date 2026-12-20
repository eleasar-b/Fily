using System.Net;
using System.Net.Http.Json;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Host.Identity;
using EByte.Fily.Host.Tests.Fakes;
using EByte.Fily.Host.Uploads;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of quotas, the administration of accounts and the directory.</summary>
public sealed class UserTests
{
    /// <summary>
    /// An upload that does not fit is refused before any byte; unfinished uploads count too, until
    /// they are a day old and can no longer be continued.
    /// </summary>
    [Fact]
    public async Task EnforcesTheQuotaWhenAnUploadStarts()
    {
        var manualTimeProvider = new ManualTimeProvider();
        using var filyTestServer = new FilyTestServer { DefaultQuotaBytes = 1000, TimeProvider = manualTimeProvider };
        using var httpClient = filyTestServer.CreateClient();

        using var tooLarge = await SendCreateAsync(httpClient, 1001);
        var expiring = await TusTestClient.CreateUploadAsync(httpClient, "a.bin", 600);
        using var notFitting = await SendCreateAsync(httpClient, 500);
        await TusTestClient.CreateUploadAsync(httpClient, "b.bin", 400);
        manualTimeProvider.Advance(TimeSpan.FromHours(25));
        await TusTestClient.CreateUploadAsync(httpClient, "c.bin", 1000);
        using var expired = await TusTestClient.SendPatchAsync(httpClient, expiring, 0, TusTestClient.RandomBytes(600));

        Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
        Assert.Contains("quota", await tooLarge.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.BadRequest, notFitting.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
    }

    /// <summary>The fake metadata store splits storage as the PostgreSQL plug-in does.</summary>
    [Fact]
    public async Task SplitsStorageUsage()
    {
        using var filyTestServer = new FilyTestServer();

        await StorageUsageScenario.AssertSplitsStorageAsync(filyTestServer.Services.GetRequiredService<IMetadataStore>());
    }

    /// <summary>The fake user store records sessions as the PostgreSQL plug-in does.</summary>
    [Fact]
    public async Task TracksSessions()
    {
        await SessionScenario.AssertTracksSessionsAsync(new InMemoryUserStore());
    }

    /// <summary>
    /// The account is keyed by the sign-in plug-in and its id for the person. Requests record the
    /// session and when it and the account were last used, writing at most every few minutes; expired
    /// sessions are removed.
    /// </summary>
    [Fact]
    public async Task TracksTheSignInPluginAndLastActivity()
    {
        var manualTimeProvider = new ManualTimeProvider();
        using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = filyTestServer.CreateClient();
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("TestBrowser/1.0");
        var userStore = filyTestServer.Services.GetRequiredService<IUserStore>();

        (await httpClient.GetAsync("/api/me")).Dispose();
        var userAccount = Assert.Single(await userStore.GetAllUsersAsync(CancellationToken.None));
        var signedIn = manualTimeProvider.GetUtcNow();
        manualTimeProvider.Advance(TimeSpan.FromMinutes(4));
        (await httpClient.GetAsync("/api/me")).Dispose();
        var soonAfter = (await userStore.GetUserAsync(userAccount.Id, CancellationToken.None))!.LastActive;
        manualTimeProvider.Advance(TimeSpan.FromMinutes(2));
        (await httpClient.GetAsync("/api/me")).Dispose();
        var later = (await userStore.GetUserAsync(userAccount.Id, CancellationToken.None))!.LastActive;
        var userSession = Assert.Single(await userStore.GetSessionsAsync(userAccount.Id, CancellationToken.None));
        var sessionCleanup = filyTestServer.Services.GetRequiredService<SessionCleanup>();
        manualTimeProvider.Advance(SessionCleanup.IdleTimeout + TimeSpan.FromMinutes(1));
        var keptWhileTheCookieMayLast = await sessionCleanup.RunOnceAsync(CancellationToken.None);
        manualTimeProvider.Advance(TimeSpan.FromHours(1));
        var removed = await sessionCleanup.RunOnceAsync(CancellationToken.None);

        Assert.Equal((TestAuthenticationHandler.SignInPluginKey, TestAuthenticationHandler.Subject), (userAccount.SignInPluginKey, userAccount.ExternalId));
        Assert.Equal((signedIn, signedIn), (userAccount.LastActive, soonAfter));
        Assert.Equal(signedIn + TimeSpan.FromMinutes(6), later);
        Assert.Equal(
            (TestAuthenticationHandler.SessionIdOf(TestAuthenticationHandler.Subject), signedIn, later, "TestBrowser/1.0"),
            (userSession.Id, userSession.Created, userSession.LastActive, userSession.Client));
        Assert.Equal((0, 1), (keptWhileTheCookieMayLast, removed));
    }

    /// <summary>An upload that keeps receiving bytes stays alive past a day and keeps counting.</summary>
    [Fact]
    public async Task KeepsAnActiveUploadAlive()
    {
        var manualTimeProvider = new ManualTimeProvider();
        using var filyTestServer = new FilyTestServer { DefaultQuotaBytes = 1000, TimeProvider = manualTimeProvider };
        using var httpClient = filyTestServer.CreateClient();
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.bin", 600);

        manualTimeProvider.Advance(TimeSpan.FromHours(20));
        await TusTestClient.PatchAsync(httpClient, location, 0, TusTestClient.RandomBytes(300));
        manualTimeProvider.Advance(TimeSpan.FromHours(20));
        using var notFitting = await SendCreateAsync(httpClient, 500);
        var offset = await TusTestClient.PatchAsync(httpClient, location, 300, TusTestClient.RandomBytes(300));

        Assert.Equal(HttpStatusCode.BadRequest, notFitting.StatusCode);
        Assert.Equal(600, offset);
    }

    /// <summary>The cleanup discards uploads that can no longer be continued and keeps the others.</summary>
    [Fact]
    public async Task DiscardsExpiredUploads()
    {
        var manualTimeProvider = new ManualTimeProvider();
        using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = filyTestServer.CreateClient();
        var expired = await TusTestClient.CreateUploadAsync(httpClient, "a.bin", 600);
        manualTimeProvider.Advance(TimeSpan.FromHours(20));
        var active = await TusTestClient.CreateUploadAsync(httpClient, "b.bin", 600);
        manualTimeProvider.Advance(TimeSpan.FromHours(5));

        var count = await filyTestServer.Services.GetRequiredService<ExpiredUploadCleanup>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, count);
        Assert.Null(await filyTestServer.MetadataStore.GetUploadSessionAsync(UploadSessionId(expired), CancellationToken.None));
        Assert.NotNull(await filyTestServer.MetadataStore.GetUploadSessionAsync(UploadSessionId(active), CancellationToken.None));
    }

    /// <summary>An upload into a shared folder counts against the folder owner's quota, not the uploader's.</summary>
    [Fact]
    public async Task ChargesTheFolderOwner()
    {
        using var filyTestServer = new FilyTestServer { DefaultQuotaBytes = 1000 };
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Inbox");
        await AccessTests.SetAccessAsync(ada, folder.Id, "User", (await AccessTests.GetUserIdAsync(bob)).ToString(), "Write");
        await TusTestClient.CreateUploadAsync(ada, "a.bin", 700);

        using var intoAdasFolder = await SendCreateAsync(bob, 400, folder.Id);
        await TusTestClient.CreateUploadAsync(bob, "b.bin", 900);

        Assert.Equal(HttpStatusCode.BadRequest, intoAdasFolder.StatusCode);
    }

    /// <summary>Only administrators list accounts and change quotas; an account's own quota replaces the default.</summary>
    [Fact]
    public async Task AdministratorsManageQuotas()
    {
        using var filyTestServer = new FilyTestServer { DefaultQuotaBytes = 1000 };
        using var ada = filyTestServer.CreateClient();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        var adaId = await AccessTests.GetUserIdAsync(ada);
        var location = await TusTestClient.CreateUploadAsync(ada, "a.bin", 3);
        await TusTestClient.PatchAsync(ada, location, 0, "abc"u8.ToArray());

        using var adaLists = await ada.GetAsync("/api/admin/users");
        var userList = (await admin.GetFromJsonAsync<AdminUserListDto>("/api/admin/users"))!;
        using var updated = await admin.PutAsJsonAsync($"/api/admin/users/{adaId}", new { quotaBytes = 5000, isDisabled = false });
        await TusTestClient.CreateUploadAsync(ada, "b.bin", 4000);
        using var negative = await admin.PutAsJsonAsync($"/api/admin/users/{adaId}", new { quotaBytes = -1, isDisabled = false });
        using var notANumber = await admin.PutAsJsonAsync($"/api/admin/users/{adaId}", new { quotaBytes = "abc", isDisabled = false });

        Assert.Equal(HttpStatusCode.Forbidden, adaLists.StatusCode);
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (negative.StatusCode, notANumber.StatusCode));
        Assert.Equal(1000, userList.DefaultQuotaBytes);
        var adaEntry = Assert.Single(userList.Users, u => u.Id == adaId);
        Assert.Equal((3L, 1000L, false), (adaEntry.UsedBytes, adaEntry.EffectiveQuotaBytes!.Value, adaEntry.IsAdmin));
        Assert.True(Assert.Single(userList.Users, u => u.Name == "root").IsAdmin);
        Assert.Equal(5000, (await updated.Content.ReadFromJsonAsync<AdminUserDto>())!.EffectiveQuotaBytes);
    }

    /// <summary>A disabled person cannot use Fily; administrators cannot disable themselves.</summary>
    [Fact]
    public async Task DisabledAccountsAreLockedOut()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        var adaId = await AccessTests.GetUserIdAsync(ada);
        var adminId = await AccessTests.GetUserIdAsync(admin);

        using var disabled = await admin.PutAsJsonAsync($"/api/admin/users/{adaId}", new { quotaBytes = (long?)null, isDisabled = true });
        using var adaAfterwards = await ada.GetAsync("/api/me");
        using var selfDisabled = await admin.PutAsJsonAsync($"/api/admin/users/{adminId}", new { quotaBytes = (long?)null, isDisabled = true });

        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, adaAfterwards.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, selfDisabled.StatusCode);
    }

    /// <summary>The directory finds people by name or email and groups by name.</summary>
    [Fact]
    public async Task FindsPeopleAndGroups()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob", "legal-team");
        await AccessTests.GetUserIdAsync(bob);

        var byName = (await ada.GetFromJsonAsync<DirectoryEntryDto[]>("/api/directory?query=BO"))!;
        var byEmail = (await bob.GetFromJsonAsync<DirectoryEntryDto[]>("/api/directory?query=ada@"))!;
        var byGroup = (await ada.GetFromJsonAsync<DirectoryEntryDto[]>("/api/directory?query=legal"))!;

        Assert.Equal(("User", "bob"), (Assert.Single(byName).Kind, byName[0].Name));
        Assert.Equal("Ada Lovelace", Assert.Single(byEmail).Name);
        Assert.Equal(("Group", "legal-team"), (Assert.Single(byGroup).Kind, byGroup[0].Id));
    }

    private static Guid UploadSessionId(string location)
    {
        return Guid.ParseExact(location[(location.LastIndexOf('/') + 1)..], "N");
    }

    private static async Task<HttpResponseMessage> SendCreateAsync(HttpClient httpClient, long length, Guid? parentId = null)
    {
        using var httpRequestMessage = TusTestClient.CreateUploadRequest("x.bin", length, parentId);
        return await httpClient.SendAsync(httpRequestMessage);
    }
}
