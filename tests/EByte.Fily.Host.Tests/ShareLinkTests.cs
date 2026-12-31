using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Host.Tests.Fakes;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of share links: creating and managing them, and opening them without sign-in.</summary>
public sealed class ShareLinkTests
{
    /// <summary>
    /// A visitor without sign-in opens a folder link, browses into a subfolder and downloads; folders
    /// and files outside the link stay hidden. The folder listing marks the linked folder.
    /// </summary>
    [Fact]
    public async Task OpensAFolderLinkWithoutSignIn()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var visitor = CreateVisitor(filyTestServer);
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var contracts = await TusTestClient.CreateFolderAsync(ada, projects.Id, "Contracts");
        var inner = await TusTestClient.CreateFolderAsync(ada, contracts.Id, "Inner");
        await UploadAsync(ada, inner.Id, "nda.txt", "secret");
        await UploadAsync(ada, projects.Id, "outside.txt", "other");
        var outside = Assert.Single((await ada.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{projects.Id}/children"))!, n => n.Kind == "File");

        var link = await SetLinkAsync(ada, contracts.Id, new { expires = (DateTimeOffset?)null, passwordRequired = false });
        var share = await visitor.GetFromJsonAsync<PublicShareResponse>(link.Api);
        var top = await visitor.GetFromJsonAsync<PublicFolderResponse>($"{link.Api}/folders/{contracts.Id}");
        var below = await visitor.GetFromJsonAsync<PublicFolderResponse>($"{link.Api}/folders/{inner.Id}");
        var file = Assert.Single(below!.Children);
        var content = await visitor.GetStringAsync($"{link.Api}/files/{file.Id}/content");
        using var above = await visitor.GetAsync($"{link.Api}/folders/{projects.Id}");
        using var outsideFile = await visitor.GetAsync($"{link.Api}/files/{outside.Id}/content");
        using var withoutLink = await visitor.GetAsync($"/api/ebyte.fily.files/folders/{contracts.Id}/children");
        var listed = Assert.Single((await ada.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{projects.Id}/children"))!, n => n.Id == contracts.Id);

        Assert.Equal(("Contracts", "Ada Lovelace", false), (share!.Node.Name, share.SharedBy, share.Locked));
        Assert.Equal(("Inner", (int?)1), (Assert.Single(top!.Children).Name, top.Children[0].ItemCount));
        Assert.Null(file.ItemCount);
        Assert.Equal(["Contracts", "Inner"], below.Path.Select(n => n.Name));
        Assert.Equal("secret", content);
        Assert.Equal(HttpStatusCode.NotFound, above.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, outsideFile.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, withoutLink.StatusCode);
        Assert.True(listed.HasLink);
    }

    /// <summary>A link to a file downloads that file and nothing else.</summary>
    [Fact]
    public async Task OpensAFileLink()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var visitor = CreateVisitor(filyTestServer);
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Reports");
        await UploadAsync(ada, folder.Id, "q4.pdf", "q4");
        var file = Assert.Single((await ada.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{folder.Id}/children"))!);

        var link = await SetLinkAsync(ada, file.Id, new { expires = (DateTimeOffset?)null, passwordRequired = false });
        var share = await visitor.GetFromJsonAsync<PublicShareResponse>(link.Api);
        using var download = await visitor.GetAsync($"{link.Api}/files/{file.Id}/content");
        using var folderOfFile = await visitor.GetAsync($"{link.Api}/folders/{folder.Id}");

        Assert.Equal(("File", "q4.pdf", 2L), (share!.Node.Kind, share.Node.Name, share.Node.Size));
        Assert.Equal("q4", await download.Content.ReadAsStringAsync());
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(HttpStatusCode.NotFound, folderOfFile.StatusCode);
    }

    /// <summary>
    /// A link with a password stays locked until the right password; a new password locks it again.
    /// Changing settings keeps the link's URL.
    /// </summary>
    [Fact]
    public async Task AsksForThePassword()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var visitor = CreateVisitor(filyTestServer);
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Private");
        var link = await SetLinkAsync(ada, folder.Id, new { expires = (DateTimeOffset?)null, passwordRequired = true, password = "correct-horse" });

        var locked = await visitor.GetFromJsonAsync<PublicShareResponse>(link.Api);
        using var lockedFolder = await visitor.GetAsync($"{link.Api}/folders/{folder.Id}");
        using var wrong = await visitor.PostAsJsonAsync($"{link.Api}/unlock", new { password = "wrong" });
        using var right = await visitor.PostAsJsonAsync($"{link.Api}/unlock", new { password = "correct-horse" });
        var unlocked = await visitor.GetFromJsonAsync<PublicShareResponse>(link.Api);
        using var unlockedFolder = await visitor.GetAsync($"{link.Api}/folders/{folder.Id}");
        var kept = await SetLinkAsync(ada, folder.Id, new { expires = (DateTimeOffset?)null, passwordRequired = true });
        var stillUnlocked = await visitor.GetFromJsonAsync<PublicShareResponse>(link.Api);
        var changed = await SetLinkAsync(ada, folder.Id, new { expires = (DateTimeOffset?)null, passwordRequired = true, password = "correct-horse" });
        var lockedAgain = await visitor.GetFromJsonAsync<PublicShareResponse>(link.Api);

        Assert.True(locked!.Locked);
        await ProblemTests.AssertProblemAsync(lockedFolder, 403, "files.password-required");
        await ProblemTests.AssertProblemAsync(wrong, 403, "files.wrong-password");
        Assert.Equal(HttpStatusCode.NoContent, right.StatusCode);
        Assert.False(unlocked!.Locked);
        Assert.Equal(HttpStatusCode.OK, unlockedFolder.StatusCode);
        Assert.False(stillUnlocked!.Locked);
        Assert.True(lockedAgain!.Locked);
        Assert.Equal([link.Path, link.Path], new[] { kept.Path, changed.Path });
        Assert.True(changed.HasPassword);
    }

    /// <summary>After ten attempts in a few minutes, even the right password is refused for a while.</summary>
    [Fact]
    public async Task LimitsPasswordAttempts()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var visitor = CreateVisitor(filyTestServer);
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Private");
        var link = await SetLinkAsync(ada, folder.Id, new { expires = (DateTimeOffset?)null, passwordRequired = true, password = "correct-horse" });

        for (var i = 0; i < 10; i++)
        {
            using var wrong = await visitor.PostAsJsonAsync($"{link.Api}/unlock", new { password = "guess" + i });
            Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        }

        using var limited = await visitor.PostAsJsonAsync($"{link.Api}/unlock", new { password = "correct-horse" });

        await ProblemTests.AssertProblemAsync(limited, 429, "files.too-many-attempts");
    }

    /// <summary>An expired or removed link does not exist; an expiry in the past is refused.</summary>
    [Fact]
    public async Task ExpiredAndRemovedLinksStopWorking()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var visitor = CreateVisitor(filyTestServer);
        var first = await TusTestClient.CreateFolderInRootAsync(ada, "First");
        var second = await TusTestClient.CreateFolderInRootAsync(ada, "Second");
        var expiring = await SetLinkAsync(ada, first.Id, new { expires = DateTimeOffset.UtcNow.AddDays(1), passwordRequired = false });
        var removed = await SetLinkAsync(ada, second.Id, new { expires = (DateTimeOffset?)null, passwordRequired = false });

        // The files plug-in keeps its links as JSON in its own data store.
        DataCollectionSchema links = new("EByte.Fily.Files", "links", [new DataIndexSchema("nodeId", DataFieldType.Uuid, true), new DataIndexSchema("createdBy", DataFieldType.Uuid, false)]);
        var page = await filyTestServer.PluginDataProvider.QueryAsync(
            links, new DataQueryRequest([new DataFilter("nodeId", DataFilterOperator.Equal, [first.Id])], null, false, 1, null), CancellationToken.None);
        var stored = Assert.Single(page.Items);
        var body = JsonNode.Parse(stored.Json)!;
        body["expires"] = DateTimeOffset.UtcNow.AddSeconds(-1);
        await filyTestServer.PluginDataProvider.WriteAsync([new DataWrite(links, stored.Key, body.ToJsonString(), stored.Version)], CancellationToken.None);
        using var expired = await visitor.GetAsync(expiring.Api);
        using var remove = await ada.DeleteAsync($"/api/ebyte.fily.files/{second.Id}/link");
        using var afterRemove = await visitor.GetAsync(removed.Api);
        using var noLink = await ada.GetAsync($"/api/ebyte.fily.files/{second.Id}/link");
        using var pastExpiry = await ada.PutAsJsonAsync($"/api/ebyte.fily.files/{second.Id}/link", new { expires = DateTimeOffset.UtcNow.AddMinutes(-1), passwordRequired = false });
        // Leaving it out must not count as "no password".
        using var withoutPasswordRequired = await ada.PutAsJsonAsync($"/api/ebyte.fily.files/{second.Id}/link", new { expires = (DateTimeOffset?)null });
        using var unknown = await visitor.GetAsync("/api/ebyte.fily.files/public/no-such-token");

        await ProblemTests.AssertProblemAsync(expired, 404, "files.link-not-found");
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterRemove.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, noLink.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, pastExpiry.StatusCode);
        await ProblemTests.AssertProblemAsync(withoutPasswordRequired, 400, "fily.invalid-request");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    /// <summary>
    /// A link survives its node's stay in the trash and works again after a restore; once the node is
    /// purged, the link is deleted from the store and leaves the person's links.
    /// </summary>
    [Fact]
    public async Task KeepsLinksInTheTrashAndDropsThemOncePurged()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var visitor = CreateVisitor(filyTestServer);
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Shared");
        var link = await SetLinkAsync(ada, folder.Id, new { passwordRequired = false });

        using (var trash = await ada.DeleteAsync($"/api/ebyte.fily.files/{folder.Id}"))
        {
            trash.EnsureSuccessStatusCode();
        }

        using (var restore = await ada.PostAsync($"/api/ebyte.fily.files/trash/{folder.Id}/restore", null))
        {
            restore.EnsureSuccessStatusCode();
        }

        using var afterRestore = await visitor.GetAsync(link.Api);
        Assert.Equal(HttpStatusCode.OK, afterRestore.StatusCode);

        using (var trash = await ada.DeleteAsync($"/api/ebyte.fily.files/{folder.Id}"))
        {
            trash.EnsureSuccessStatusCode();
        }

        using (var purge = await ada.DeleteAsync($"/api/ebyte.fily.files/trash/{folder.Id}"))
        {
            purge.EnsureSuccessStatusCode();
        }

        Assert.Equal(1, await CountLinksAsync(filyTestServer));
        Assert.Empty((await ada.GetFromJsonAsync<ShareLinkOverviewResponse[]>("/api/ebyte.fily.files/links"))!);
        Assert.Equal(0, await CountLinksAsync(filyTestServer));
        using var afterPurge = await visitor.GetAsync(link.Api);
        Assert.Equal(HttpStatusCode.NotFound, afterPurge.StatusCode);
    }

    /// <summary>Changes to the same link at once all succeed; the last one wins. Each loses at most three times, below the retry limit.</summary>
    [Fact]
    public async Task ChangesALinkFromSeveralRequestsAtOnce()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Busy");

        var requests = Enumerable.Range(1, 4).Select(i => ada.PutAsJsonAsync($"/api/ebyte.fily.files/{folder.Id}/link", new { expires = DateTimeOffset.UtcNow.AddDays(i), passwordRequired = false }));
        var responses = await Task.WhenAll(requests);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, await CountLinksAsync(filyTestServer));
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    /// <summary>
    /// Creating links needs share access, and a link works only while its creator may still share the
    /// node: taking that access away stops it.
    /// </summary>
    [Fact]
    public async Task LinksNeedShareAccess()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        using var visitor = CreateVisitor(filyTestServer);
        var bobId = (await AccessTests.GetUserIdAsync(bob)).ToString();
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Team");
        var home = await ada.GetFromJsonAsync<NodeResponse>("/api/ebyte.fily.files/folders/root");

        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId, "Write");
        using var withWrite = await bob.PutAsJsonAsync($"/api/ebyte.fily.files/{folder.Id}/link", new { passwordRequired = false });
        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId, "Share");
        var link = await SetLinkAsync(bob, folder.Id, new { passwordRequired = false });
        using var whileShared = await visitor.GetAsync(link.Api);
        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId, "Read");
        using var afterDowngrade = await visitor.GetAsync(link.Api);
        using var homeLink = await ada.PutAsJsonAsync($"/api/ebyte.fily.files/{home!.Id}/link", new { passwordRequired = false });

        Assert.Equal(HttpStatusCode.Forbidden, withWrite.StatusCode);
        Assert.Equal(HttpStatusCode.OK, whileShared.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterDowngrade.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, homeLink.StatusCode);
    }

    /// <summary>
    /// A closer grant that leaves the creator less than share access hides that folder from the link:
    /// it is not listed, and neither it nor its files open.
    /// </summary>
    [Fact]
    public async Task HidesFoldersTheCreatorMayNotShare()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        using var visitor = CreateVisitor(filyTestServer);
        var bobId = (await AccessTests.GetUserIdAsync(bob)).ToString();
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var archive = await TusTestClient.CreateFolderAsync(ada, projects.Id, "Archive");
        await TusTestClient.CreateFolderAsync(ada, projects.Id, "Current");
        await UploadAsync(ada, archive.Id, "old.txt", "old");
        var oldFile = Assert.Single((await ada.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{archive.Id}/children"))!);
        await AccessTests.SetAccessAsync(ada, projects.Id, "User", bobId, "Share");
        await AccessTests.SetAccessAsync(ada, archive.Id, "User", bobId, "Read");

        var link = await SetLinkAsync(bob, projects.Id, new { passwordRequired = false });
        var top = await visitor.GetFromJsonAsync<PublicFolderResponse>($"{link.Api}/folders/{projects.Id}");
        using var archiveFolder = await visitor.GetAsync($"{link.Api}/folders/{archive.Id}");
        using var archiveFile = await visitor.GetAsync($"{link.Api}/files/{oldFile.Id}/content");

        Assert.Equal(["Current"], top!.Children.Select(n => n.Name));
        Assert.Equal(HttpStatusCode.NotFound, archiveFolder.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, archiveFile.StatusCode);
    }

    /// <summary>The share page and the plug-in frontends load without sign-in; the shell does not.</summary>
    [Fact]
    public async Task ServesTheSharePageWithoutSignIn()
    {
        using var filyTestServer = new FilyTestServer();
        using var visitor = CreateVisitor(filyTestServer);

        using var page = await visitor.GetAsync("/s/abc");
        using var script = await visitor.GetAsync("/apps/ebyte.fily.files/share.js");
        using var shell = await visitor.GetAsync("/files");

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("fily-share-page", await page.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, script.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, shell.StatusCode);
    }

    private static async Task<int> CountLinksAsync(FilyTestServer filyTestServer)
    {
        DataCollectionSchema links = new("EByte.Fily.Files", "links", [new DataIndexSchema("nodeId", DataFieldType.Uuid, true), new DataIndexSchema("createdBy", DataFieldType.Uuid, false)]);
        return (int)await filyTestServer.PluginDataProvider.CountAsync(links, [], CancellationToken.None);
    }

    private static HttpClient CreateVisitor(FilyTestServer filyTestServer)
    {
        var httpClient = filyTestServer.CreateClient(new() { AllowAutoRedirect = false });
        httpClient.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "1");
        return httpClient;
    }

    internal static async Task<ShareLinkResponse> SetLinkAsync(HttpClient httpClient, Guid nodeId, object settings)
    {
        using var httpResponseMessage = await httpClient.PutAsJsonAsync($"/api/ebyte.fily.files/{nodeId}/link", settings);
        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        return (await httpResponseMessage.Content.ReadFromJsonAsync<ShareLinkResponse>())!;
    }

    private static async Task UploadAsync(HttpClient httpClient, Guid folderId, string name, string content)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content);
        var location = await TusTestClient.CreateUploadAsync(httpClient, name, bytes.Length, folderId);
        await TusTestClient.PatchAsync(httpClient, location, 0, bytes);
    }
}
