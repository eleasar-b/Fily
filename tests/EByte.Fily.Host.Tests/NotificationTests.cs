using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Notifications;
using EByte.Fily.Host.Tests.Fakes;
using EByte.Fily.Host.Uploads;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Notifications: who gets them, the API of the notifications plug-in, and that it can be unloaded.</summary>
public sealed class NotificationTests : IDisposable
{
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>Sharing notifies the person, changing their access does not; sharing again after a removal replaces the notification and makes it unread.</summary>
    [Fact]
    public async Task NotifiesThePersonSomethingIsSharedWith()
    {
        await using var filyTestServer = CreateServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var bobId = (await AccessTests.GetUserIdAsync(bob)).ToString();
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Budget");

        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId, "Read");

        var notification = Assert.Single(await GetAsync(bob));
        Assert.Equal(("files.shared-with-you", "Ada Lovelace shared “Budget” with you", $"/files/{folder.Id}", false), (notification.Code, notification.Detail, notification.Link, notification.IsRead));
        Assert.Equal(("Ada Lovelace", "Budget"), (notification.Params["actor"].GetString(), notification.Params["name"].GetString()));
        Assert.Empty(await GetAsync(ada));

        await MarkAsReadAsync(bob, notification.Id);
        Assert.True(Assert.Single(await GetAsync(bob)).IsRead);
        Assert.Equal(0, await CountUnreadAsync(bob));

        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId, "Write");
        Assert.Equal(0, await CountUnreadAsync(bob));

        using var removed = await ada.DeleteAsync($"/api/ebyte.fily.files/{folder.Id}/access?principalKind=User&principalId={bobId}");
        Assert.True(removed.IsSuccessStatusCode);
        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId, "Write");
        Assert.False(Assert.Single(await GetAsync(bob)).IsRead);
        Assert.Equal(1, await CountUnreadAsync(bob));
    }

    /// <summary>A group's members get it, but not the person who shared, disabled accounts or people outside the group.</summary>
    [Fact]
    public async Task NotifiesTheMembersOfAGroup()
    {
        await using var filyTestServer = CreateServer();
        using var ada = TestUsers.CreateClient(filyTestServer, "ada", "legal");
        using var bob = TestUsers.CreateClient(filyTestServer, "bob", "legal");
        using var carol = TestUsers.CreateClient(filyTestServer, "carol", "legal");
        using var dave = TestUsers.CreateClient(filyTestServer, "dave", "sales");
        await AccessTests.GetUserIdAsync(bob);
        await AccessTests.GetUserIdAsync(dave);
        var carolId = await AccessTests.GetUserIdAsync(carol);
        var userStore = filyTestServer.Services.GetRequiredService<IUserStore>();
        await userStore.SetDisabledAsync(carolId, true, CancellationToken.None);
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Contracts");

        await AccessTests.SetAccessAsync(ada, folder.Id, "Group", "legal", "Read");

        await userStore.SetDisabledAsync(carolId, false, CancellationToken.None);
        Assert.Equal("ada shared “Contracts” with the group legal", Assert.Single(await GetAsync(bob)).Detail);
        Assert.Empty(await GetAsync(ada));
        Assert.Empty(await GetAsync(carol));
        Assert.Empty(await GetAsync(dave));
    }

    /// <summary>Nobody can mark another person's notifications as read or delete them, neither by id nor with "all".</summary>
    [Fact]
    public async Task KeepsPeoplesNotificationsApart()
    {
        await using var filyTestServer = CreateServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        await NotifyAsync(filyTestServer, await AccessTests.GetUserIdAsync(bob), "one");
        var notification = Assert.Single(await GetAsync(bob));

        await MarkAsReadAsync(ada, notification.Id, "unknown");
        await MarkAsReadAsync(ada);
        await DeleteAsync(ada, notification.Id);
        await DeleteAsync(ada);

        Assert.Equal(1, await CountUnreadAsync(bob));
    }

    /// <summary>Pages go from the newest to the oldest, one or all can be deleted, and wrong values are refused.</summary>
    [Fact]
    public async Task PagesMarksAndDeletes()
    {
        await using var filyTestServer = CreateServer();
        await PageMarkAndDeleteAsync(filyTestServer);
    }

    /// <summary>The same with the real data store, which keeps nothing of the plug-in after unloading.</summary>
    [PostgreSqlFact]
    public async Task PagesMarksAndDeletesInPostgreSql()
    {
        await using var filyTestServer = CreatePostgreSqlServer();
        await PageMarkAndDeleteAsync(filyTestServer);

        await Task.Yield();
        AssertUnloads(filyTestServer);
    }

    /// <summary>Notifications older than 90 days are deleted.</summary>
    [Fact]
    public async Task DeletesOldNotifications()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = CreateServer(manualTimeProvider);
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var bobId = await AccessTests.GetUserIdAsync(bob);
        await NotifyAsync(filyTestServer, bobId, "old");
        manualTimeProvider.Advance(TimeSpan.FromDays(2));
        await NotifyAsync(filyTestServer, bobId, "new");
        manualTimeProvider.Advance(TimeSpan.FromDays(89));
        filyTestServer.Services.GetRequiredService<PluginHost>().Reload("EByte.Fily.Notifications");

        // The cleanup runs in the background when the plug-in starts.
        var notifications = await GetAsync(bob);
        for (var i = 0; i < 100 && notifications.Length > 1; i++)
        {
            await Task.Delay(50);
            notifications = await GetAsync(bob);
        }

        Assert.Equal("new", Assert.Single(notifications).Detail);
    }

    /// <summary>People hear once when their storage reaches 90 % and once when it is full, and again after they made room.</summary>
    [Fact]
    public async Task WarnsWhenStorageIsAlmostFull()
    {
        await using var filyTestServer = CreateServer();
        await FillStorageAsync(filyTestServer);
    }

    /// <summary>Lowering a person's quota warns them right away, without waiting for their next upload.</summary>
    [Fact]
    public async Task WarnsWhenAnAdministratorLowersTheQuota()
    {
        await using var filyTestServer = CreateServer();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        await UploadAsync(bob, "a.bin", 500);
        var bobId = await AccessTests.GetUserIdAsync(bob);

        using var lowered = await admin.PutAsJsonAsync($"/api/admin/users/{bobId}/quota", new { kind = "Custom", bytes = 400 });

        Assert.True(lowered.IsSuccessStatusCode);
        Assert.Equal("Your storage is full", Assert.Single(await GetAsync(bob)).Detail);
    }

    /// <summary>What an administrator changes while an account is disabled does not use up the warning.</summary>
    [Fact]
    public async Task WarnsAfterADisabledAccountIsEnabled()
    {
        await using var filyTestServer = CreateServer();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        await UploadAsync(bob, "a.bin", 950);
        var bobId = await AccessTests.GetUserIdAsync(bob);
        var userStore = filyTestServer.Services.GetRequiredService<IUserStore>();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        await userStore.SetDisabledAsync(bobId, true, CancellationToken.None);
        using var lowered = await admin.PutAsJsonAsync($"/api/admin/users/{bobId}/quota", new { kind = "Custom", bytes = 1000 });
        Assert.True(lowered.IsSuccessStatusCode);
        await userStore.SetDisabledAsync(bobId, false, CancellationToken.None);
        Assert.Empty(await GetAsync(bob));

        await UploadAsync(bob, "b.bin", 10);
        Assert.Equal("Your storage is 96% full", Assert.Single(await GetAsync(bob)).Detail);
    }

    /// <summary>An abandoned upload that is discarded makes room, so people hear again when their storage fills up.</summary>
    [Fact]
    public async Task WarnsAgainAfterAnAbandonedUploadIsDiscarded()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = CreateServer(manualTimeProvider);
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var bobId = await AccessTests.GetUserIdAsync(bob);
        await filyTestServer.Services.GetRequiredService<IUserStore>().SetQuotaAsync(bobId, Quota.Custom(1000), CancellationToken.None);
        await TusTestClient.CreateUploadAsync(bob, "abandoned.bin", 450);
        await UploadAsync(bob, "a.bin", 500);
        Assert.Single(await GetAsync(bob));
        await DeleteAsync(bob);

        manualTimeProvider.Advance(TimeSpan.FromHours(25));
        Assert.Equal(1, await filyTestServer.Services.GetRequiredService<ExpiredUploadCleanup>().RunOnceAsync(CancellationToken.None));
        await UploadAsync(bob, "b.bin", 450);

        Assert.Equal("Your storage is 95% full", Assert.Single(await GetAsync(bob)).Detail);
    }

    /// <summary>The same as <see cref="WarnsWhenStorageIsAlmostFull"/> with the real store, which remembers what the person has heard.</summary>
    [PostgreSqlFact]
    public async Task WarnsWhenStorageIsAlmostFullInPostgreSql()
    {
        await using var filyTestServer = CreatePostgreSqlServer();
        await FillStorageAsync(filyTestServer);
    }

    /// <summary>The plug-in unloads completely while a tab is connected, and sharing works without it.</summary>
    [Fact]
    public async Task UnloadsWhileATabIsConnected()
    {
        await using var filyTestServer = CreateServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var bobId = await AccessTests.GetUserIdAsync(bob);
        using var tab = await bob.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead);
        using var streamReader = new StreamReader(await tab.Content.ReadAsStreamAsync());
        await NotifyAsync(filyTestServer, bobId, "one");
        string? line;
        do
        {
            line = await streamReader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        while (line is not (null or "data: notifications-changed"));

        Assert.NotNull(line);
        await MarkAsReadAsync(bob);
        Assert.Single(await GetAsync(bob));

        await Task.Yield();
        AssertUnloads(filyTestServer);

        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Budget");
        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId.ToString(), "Read");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static async Task PageMarkAndDeleteAsync(FilyTestServer filyTestServer)
    {
        using var bob = TestUsers.CreateClient(filyTestServer, "bob-" + Guid.NewGuid().ToString("N"));
        var bobId = await AccessTests.GetUserIdAsync(bob);
        foreach (var detail in new[] { "one", "two", "three" })
        {
            await NotifyAsync(filyTestServer, bobId, detail);
        }

        var firstPage = (await bob.GetFromJsonAsync<NotificationPageResponse>("/api/ebyte.fily.notifications?limit=2"))!;
        var secondPage = (await bob.GetFromJsonAsync<NotificationPageResponse>($"/api/ebyte.fily.notifications?limit=2&cursor={Uri.EscapeDataString(firstPage.NextCursor!)}"))!;
        Assert.Equal(["three", "two"], firstPage.Items.Select(n => n.Detail));
        Assert.Equal("one", Assert.Single(secondPage.Items).Detail);
        Assert.Null(secondPage.NextCursor);

        Assert.Equal(3, await CountUnreadAsync(bob));
        await MarkAsReadAsync(bob, "a\0b", string.Empty);
        Assert.Equal(3, await CountUnreadAsync(bob));
        await MarkAsReadAsync(bob);
        Assert.Equal(0, await CountUnreadAsync(bob));

        foreach (var query in new[] { "limit=0", "limit=101", "cursor=nonsense" })
        {
            using var httpResponseMessage = await bob.GetAsync($"/api/ebyte.fily.notifications?{query}");
            Assert.Equal(HttpStatusCode.BadRequest, httpResponseMessage.StatusCode);
        }

        await DeleteAsync(bob, firstPage.Items[1].Id);
        await DeleteAsync(bob, firstPage.Items[1].Id);
        Assert.Equal(["three", "one"], (await GetAsync(bob)).Select(n => n.Detail));
        await DeleteAsync(bob);
        Assert.Empty(await GetAsync(bob));
    }

    private static async Task FillStorageAsync(FilyTestServer filyTestServer)
    {
        using var bob = TestUsers.CreateClient(filyTestServer, "bob-" + Guid.NewGuid().ToString("N"));
        var bobId = await AccessTests.GetUserIdAsync(bob);
        await filyTestServer.Services.GetRequiredService<IUserStore>().SetQuotaAsync(bobId, Quota.Custom(1000), CancellationToken.None);

        await UploadAsync(bob, "a.bin", 899);
        Assert.Empty(await GetAsync(bob));

        await UploadAsync(bob, "b.bin", 50);
        var almostFull = Assert.Single(await GetAsync(bob));
        Assert.Equal(("fily.storage-almost-full", "Your storage is 94% full", 94, "/account"), (almostFull.Code, almostFull.Detail, almostFull.Params["percent"].GetInt32(), almostFull.Link));

        // Still almost full: nothing new to hear.
        await DeleteAsync(bob);
        await UploadAsync(bob, "c.bin", 10);
        Assert.Empty(await GetAsync(bob));

        await UploadAsync(bob, "d.bin", 41);
        Assert.Equal("fily.storage-full", Assert.Single(await GetAsync(bob)).Code);

        await DeleteAsync(bob);
        var bigFile = (await TusTestClient.GetRootChildrenAsync(bob)).Single(n => n.Name == "a.bin");
        using var trashed = await bob.DeleteAsync($"/api/ebyte.fily.files/{bigFile.Id}");
        using var removed = await bob.DeleteAsync($"/api/ebyte.fily.files/trash/{bigFile.Id}");
        Assert.True(removed.IsSuccessStatusCode);
        Assert.Empty(await GetAsync(bob));
        await UploadAsync(bob, "e.bin", 850);
        Assert.Equal("Your storage is 95% full", Assert.Single(await GetAsync(bob)).Detail);
    }

    private static async Task UploadAsync(HttpClient httpClient, string fileName, int length)
    {
        var location = await TusTestClient.CreateUploadAsync(httpClient, fileName, length);
        await TusTestClient.PatchAsync(httpClient, location, 0, TusTestClient.RandomBytes(length));
    }

    private static Task NotifyAsync(FilyTestServer filyTestServer, Guid userId, string detail)
    {
        return filyTestServer.Services.GetRequiredService<INotifier>().NotifyAsync(PrincipalKind.User, userId.ToString(), null, new Notification("test.happened", detail));
    }

    private static async Task<NotificationResponse[]> GetAsync(HttpClient httpClient)
    {
        return (await httpClient.GetFromJsonAsync<NotificationPageResponse>("/api/ebyte.fily.notifications"))!.Items;
    }

    private static async Task<int> CountUnreadAsync(HttpClient httpClient)
    {
        return (await httpClient.GetFromJsonAsync<JsonElement>("/api/ebyte.fily.notifications/unread-count")).GetProperty("count").GetInt32();
    }

    private static async Task MarkAsReadAsync(HttpClient httpClient, params string[] ids)
    {
        using var httpResponseMessage = await httpClient.PostAsJsonAsync("/api/ebyte.fily.notifications/read", new { ids = ids.Length > 0 ? ids : null });
        Assert.Equal(HttpStatusCode.NoContent, httpResponseMessage.StatusCode);
    }

    private static async Task DeleteAsync(HttpClient httpClient, string? id = null)
    {
        using var httpResponseMessage = await httpClient.DeleteAsync("/api/ebyte.fily.notifications" + (id is null ? null : "/" + Uri.EscapeDataString(id)));
        Assert.Equal(HttpStatusCode.NoContent, httpResponseMessage.StatusCode);
    }

    private static void AssertUnloads(FilyTestServer filyTestServer)
    {
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("EByte.Fily.Notifications");
        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
    }

    private FilyTestServer CreatePostgreSqlServer()
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), TestPlugins.PostgreSql, TestPlugins.Files, TestPlugins.Notifications);
        var settings = new Dictionary<string, string> { ["Fily:PostgreSql:ConnectionString"] = PostgreSqlFactAttribute.ConnectionString ?? string.Empty };
        return new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: true);
    }

    private FilyTestServer CreateServer(TimeProvider? timeProvider = null)
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), TestPlugins.Files, TestPlugins.Notifications);
        return new FilyTestServer(pluginDirectory, new Dictionary<string, string>(), fakeMetadataAndLeases: true, fakeBlobs: true)
        {
            TimeProvider = timeProvider,
        };
    }
}
