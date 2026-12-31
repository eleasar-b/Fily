using System.Net;
using System.Net.Http.Json;
using EByte.Fily.Host.Storage;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of renaming, moving, copying and deleting, and of the trash.</summary>
public sealed class FileOperationTests
{
    /// <summary>A node can be renamed and moved; taken names, cycles and the home folder are refused.</summary>
    [Fact]
    public async Task RenamesAndMoves()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var photos = await TusTestClient.CreateFolderInRootAsync(httpClient, "Photos");
        var archive = await TusTestClient.CreateFolderInRootAsync(httpClient, "Archive");
        var inner = await TusTestClient.CreateFolderAsync(httpClient, photos.Id, "Inner");
        await TusTestClient.CreateFolderAsync(httpClient, archive.Id, "Taken");

        using var renamed = await httpClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{inner.Id}", new { name = "2026" });
        using var moved = await httpClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{inner.Id}", new { parentId = archive.Id });
        using var taken = await httpClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{inner.Id}", new { name = "taken" });
        using var intoItself = await httpClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{archive.Id}", new { parentId = inner.Id });
        using var home = await httpClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{archive.ParentId}", new { name = "x" });
        using var badName = await httpClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{photos.Id}", new { name = "a/b" });

        Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        await ProblemTests.AssertProblemAsync(intoItself, 400, "files.into-itself");
        await ProblemTests.AssertProblemAsync(home, 400, "files.home-folder");
        Assert.Equal(HttpStatusCode.BadRequest, badName.StatusCode);
        Assert.Empty((await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{photos.Id}/children"))!);
        Assert.Equal(["2026", "Taken"], (await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{archive.Id}/children"))!.Select(n => n.Name));
    }

    /// <summary>A copy of a folder holds copies of what is in it, but not what is in the trash; a second copy gets a number.</summary>
    [Fact]
    public async Task CopiesFoldersWithTheirContent()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var photos = await TusTestClient.CreateFolderInRootAsync(httpClient, "Photos");
        var inner = await TusTestClient.CreateFolderAsync(httpClient, photos.Id, "Inner");
        var file = await UploadAsync(httpClient, inner.Id, "a.txt", "abc"u8.ToArray());
        var deleted = await UploadAsync(httpClient, inner.Id, "deleted.txt", "x"u8.ToArray());
        await DeleteAsync(httpClient, deleted.Id);

        var firstCopy = await CopyAsync(httpClient, photos.Id, photos.ParentId!.Value);
        var secondCopy = await CopyAsync(httpClient, file.Id, inner.Id);
        using var intoItself = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/{photos.Id}/copy", new { parentId = inner.Id });
        using var withoutTarget = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/{photos.Id}/copy", new { });

        Assert.Equal(("Photos (2)", "Manage"), (firstCopy.Name, firstCopy.Access));
        Assert.Equal("a (2).txt", secondCopy.Name);
        await ProblemTests.AssertProblemAsync(intoItself, 400, "files.into-itself");
        await ProblemTests.AssertProblemAsync(withoutTarget, 400, "fily.invalid-request");
        var copiedInner = Assert.Single((await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{firstCopy.Id}/children"))!);
        var copiedFile = Assert.Single((await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{copiedInner.Id}/children"))!);
        Assert.NotEqual(file.Id, copiedFile.Id);
        Assert.Equal("abc"u8.ToArray(), await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{copiedFile.Id}/content"));
    }

    /// <summary>A name longer than 255 characters is refused; a copy of a 255-character name is shortened to fit its number.</summary>
    [Fact]
    public async Task KeepsNamesWithinTheMaximumLength()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var root = (await httpClient.GetFromJsonAsync<NodeResponse>("/api/ebyte.fily.files/folders/root"))!;
        var longName = new string('o', 251) + ".txt";
        var file = await UploadAsync(httpClient, null, longName, "abc"u8.ToArray());

        using var tooLong = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{root.Id}/children", new { name = new string('o', 256) });
        var copy = await CopyAsync(httpClient, file.Id, root.Id);

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(new string('o', 247) + " (2).txt", copy.Name);
    }

    /// <summary>
    /// A deleted node is gone from its folder and frees its name; it comes back with a number if the name is
    /// taken. Removing it for good deletes its blob once the cleanup runs, but not a blob a copy still uses.
    /// </summary>
    [Fact]
    public async Task DeletesRestoresAndRemovesForGood()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = filyTestServer.CreateClient();
        var folder = await TusTestClient.CreateFolderInRootAsync(httpClient, "Docs");
        var file = await UploadAsync(httpClient, folder.Id, "a.txt", "abc"u8.ToArray());
        var copy = await CopyAsync(httpClient, file.Id, folder.Id);
        var other = await UploadAsync(httpClient, folder.Id, "b.txt", "def"u8.ToArray());
        var sharedBlobId = (await filyTestServer.MetadataStore.GetNodeAsync(file.Id, CancellationToken.None))!.BlobId!;
        var otherBlobId = (await filyTestServer.MetadataStore.GetNodeAsync(other.Id, CancellationToken.None))!.BlobId!;

        await DeleteAsync(httpClient, folder.Id);
        using var gone = await httpClient.GetAsync($"/api/ebyte.fily.files/{file.Id}/content");
        var replacement = await TusTestClient.CreateFolderInRootAsync(httpClient, "Docs");
        var trash = (await httpClient.GetFromJsonAsync<TrashItemResponse[]>("/api/ebyte.fily.files/trash"))!;
        using var restored = await httpClient.PostAsync($"/api/ebyte.fily.files/trash/{folder.Id}/restore", null);
        var names = (await TusTestClient.GetRootChildrenAsync(httpClient)).Select(n => n.Name);

        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal((folder.Id, "", (int?)3), (Assert.Single(trash).Id, trash[0].Location, trash[0].ItemCount));
        Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);
        Assert.Equal(["Docs", "Docs (2)"], names.Order());
        Assert.NotEqual(replacement.Id, folder.Id);

        await DeleteAsync(httpClient, file.Id);
        await DeleteAsync(httpClient, other.Id);
        using var removedFile = await httpClient.DeleteAsync($"/api/ebyte.fily.files/trash/{file.Id}");
        using var emptied = await httpClient.DeleteAsync("/api/ebyte.fily.files/trash");
        var storageCleanup = filyTestServer.Services.GetRequiredService<StorageCleanup>();
        var tooEarly = await storageCleanup.RunOnceAsync(CancellationToken.None);
        manualTimeProvider.Advance(TimeSpan.FromHours(2));
        var cleaned = await storageCleanup.RunOnceAsync(CancellationToken.None);

        Assert.Equal(HttpStatusCode.NoContent, removedFile.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, emptied.StatusCode);
        Assert.Empty((await httpClient.GetFromJsonAsync<TrashItemResponse[]>("/api/ebyte.fily.files/trash"))!);
        Assert.Equal((0, 0), tooEarly);
        Assert.Equal((0, 1), cleaned);
        Assert.True(filyTestServer.BlobStore.Contains(sharedBlobId));
        Assert.False(filyTestServer.BlobStore.Contains(otherBlobId));
        Assert.Equal("abc"u8.ToArray(), await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{copy.Id}/content"));
    }

    /// <summary>The cleanup removes what has been in the trash longer than the retention, and nothing newer; the API tells the retention.</summary>
    [Fact]
    public async Task EmptiesTheTrashAfterTheRetention()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider, ExtraSettings = new Dictionary<string, string> { ["Fily:Trash:RetentionDays"] = "7" } };
        using var httpClient = filyTestServer.CreateClient();
        var old = await UploadAsync(httpClient, null, "old.txt", "a"u8.ToArray());
        var recent = await UploadAsync(httpClient, null, "recent.txt", "b"u8.ToArray());
        await DeleteAsync(httpClient, old.Id);
        manualTimeProvider.Advance(TimeSpan.FromDays(6));
        await DeleteAsync(httpClient, recent.Id);
        manualTimeProvider.Advance(TimeSpan.FromDays(1.5));

        var (nodeCount, _) = await filyTestServer.Services.GetRequiredService<StorageCleanup>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, nodeCount);
        Assert.Equal(recent.Id, Assert.Single((await httpClient.GetFromJsonAsync<TrashItemResponse[]>("/api/ebyte.fily.files/trash"))!).Id);
        Assert.Equal(7, (await httpClient.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/ebyte.fily.files/trash/retention")).GetProperty("days").GetInt32());
    }

    /// <summary>
    /// Read access does not allow deleting; write access to the folder does, and both the person who deleted
    /// and the owner find it in their trash. A deleted folder's share link stops working.
    /// </summary>
    [Fact]
    public async Task DeletingNeedsWriteAccessToTheFolder()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        using var visitor = filyTestServer.CreateClient();
        visitor.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "1");
        var bobId = (await AccessTests.GetUserIdAsync(bob)).ToString();
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var readOnly = await TusTestClient.CreateFolderInRootAsync(ada, "ReadOnly");
        var plan = await TusTestClient.CreateFolderAsync(ada, projects.Id, "Plan");
        var notes = await TusTestClient.CreateFolderAsync(ada, readOnly.Id, "Notes");
        await AccessTests.SetAccessAsync(ada, projects.Id, "User", bobId, "Write");
        await AccessTests.SetAccessAsync(ada, readOnly.Id, "User", bobId, "Read");
        using var linkResponse = await ada.PutAsJsonAsync($"/api/ebyte.fily.files/{plan.Id}/link", new { passwordRequired = false });
        var link = (await linkResponse.Content.ReadFromJsonAsync<ShareLinkResponse>())!;

        using var refused = await bob.DeleteAsync($"/api/ebyte.fily.files/{notes.Id}");
        using var sharedRoot = await bob.DeleteAsync($"/api/ebyte.fily.files/{projects.Id}");
        using var deleted = await bob.DeleteAsync($"/api/ebyte.fily.files/{plan.Id}");
        using var publicLink = await visitor.GetAsync(link.Api);
        var bobTrash = (await bob.GetFromJsonAsync<TrashItemResponse[]>("/api/ebyte.fily.files/trash"))!;
        var adaTrash = (await ada.GetFromJsonAsync<TrashItemResponse[]>("/api/ebyte.fily.files/trash"))!;

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, sharedRoot.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, publicLink.StatusCode);
        Assert.Equal((plan.Id, "Projects"), (Assert.Single(bobTrash).Id, bobTrash[0].Location));
        Assert.Equal(plan.Id, Assert.Single(adaTrash).Id);
    }

    /// <summary>A copy counts against the target owner's quota; moving into another person's space is refused.</summary>
    [Fact]
    public async Task CopiesWithinTheQuotaAndMovesWithinOneSpace()
    {
        using var filyTestServer = new FilyTestServer { DefaultQuotaBytes = 5 };
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var adaId = (await AccessTests.GetUserIdAsync(ada)).ToString();
        var bobFolder = await TusTestClient.CreateFolderInRootAsync(bob, "Inbox");
        await AccessTests.SetAccessAsync(bob, bobFolder.Id, "User", adaId, "Write");
        var file = await UploadAsync(ada, null, "a.txt", "abc"u8.ToArray());

        var copy = await CopyAsync(ada, file.Id, bobFolder.Id);
        using var overQuota = await ada.PostAsJsonAsync($"/api/ebyte.fily.files/{file.Id}/copy", new { parentId = file.ParentId });
        using var moved = await ada.PatchAsJsonAsync($"/api/ebyte.fily.files/{file.Id}", new { parentId = bobFolder.Id });

        Assert.Equal(bobFolder.OwnerId, copy.OwnerId);
        await ProblemTests.AssertProblemAsync(overQuota, 507, "fily.quota-exceeded");
        await ProblemTests.AssertProblemAsync(moved, 400, "files.other-space");
    }

    /// <summary>An upload whose folder is removed for good before it finishes is discarded with its blob.</summary>
    [Fact]
    public async Task DiscardsAnUploadWhoseFolderIsGone()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var folder = await TusTestClient.CreateFolderInRootAsync(httpClient, "Inbox");
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.bin", 4, folder.Id);
        await TusTestClient.PatchAsync(httpClient, location, 0, "ab"u8.ToArray());
        await DeleteAsync(httpClient, folder.Id);
        using (var emptied = await httpClient.DeleteAsync("/api/ebyte.fily.files/trash"))
        {
            Assert.Equal(HttpStatusCode.NoContent, emptied.StatusCode);
        }

        using var finished = await TusTestClient.SendPatchAsync(httpClient, location, 2, "cd"u8.ToArray());
        using var headRequest = TusTestClient.TusRequest(HttpMethod.Head, location);
        using var head = await httpClient.SendAsync(headRequest);

        Assert.Equal(HttpStatusCode.NoContent, finished.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, head.StatusCode);
        Assert.Equal(0, filyTestServer.BlobStore.BlobCount);
    }

    internal static async Task<NodeResponse> UploadAsync(HttpClient httpClient, Guid? folderId, string name, byte[] content)
    {
        var location = await TusTestClient.CreateUploadAsync(httpClient, name, content.Length, folderId);
        await TusTestClient.PatchAsync(httpClient, location, 0, content);
        var parentId = folderId ?? (await httpClient.GetFromJsonAsync<NodeResponse>("/api/ebyte.fily.files/folders/root"))!.Id;
        return (await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{parentId}/children"))!.Single(n => n.Name == name);
    }

    internal static async Task<NodeResponse> CopyAsync(HttpClient httpClient, Guid nodeId, Guid parentId)
    {
        using var httpResponseMessage = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/{nodeId}/copy", new { parentId });
        Assert.Equal(HttpStatusCode.Created, httpResponseMessage.StatusCode);
        return (await httpResponseMessage.Content.ReadFromJsonAsync<NodeResponse>())!;
    }

    internal static async Task DeleteAsync(HttpClient httpClient, Guid nodeId)
    {
        using var httpResponseMessage = await httpClient.DeleteAsync($"/api/ebyte.fily.files/{nodeId}");
        Assert.Equal(HttpStatusCode.NoContent, httpResponseMessage.StatusCode);
    }
}
