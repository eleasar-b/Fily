using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of home folders, grants and the manage-access API.</summary>
public sealed class AccessTests
{
    /// <summary>Every person has their own home folder, and another person's folders do not exist for them.</summary>
    [Fact]
    public async Task KeepsEveryonesFilesApart()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Private");

        var bobRoot = await bob.GetFromJsonAsync<NodeResponse>("/api/ebyte.fily.files/folders/root");
        using var bobGetsFolder = await bob.GetAsync($"/api/ebyte.fily.files/folders/{folder.Id}/children");
        using var bobCreatesInFolder = await bob.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{folder.Id}/children", new { name = "x" });

        Assert.NotEqual(folder.ParentId, bobRoot!.Id);
        Assert.Empty(await TusTestClient.GetRootChildrenAsync(bob));
        Assert.Equal(HttpStatusCode.NotFound, bobGetsFolder.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, bobCreatesInFolder.StatusCode);
        Assert.Equal("Manage", folder.Access);
    }

    /// <summary>Read access lets a person list and download, not write; the folder shows up under shared with me.</summary>
    [Fact]
    public async Task ReadAccessAllowsReadingOnly()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var bobId = await GetUserIdAsync(bob);
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Reports");
        var location = await TusTestClient.CreateUploadAsync(ada, "q4.pdf", 3, folder.Id);
        await TusTestClient.PatchAsync(ada, location, 0, "abc"u8.ToArray());

        await SetAccessAsync(ada, folder.Id, "User", bobId.ToString(), "Read");

        var shared = Assert.Single((await bob.GetFromJsonAsync<NodeResponse[]>("/api/ebyte.fily.files/shared"))!);
        var file = Assert.Single((await bob.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{folder.Id}/children"))!);
        var path = (await bob.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{folder.Id}/path"))!;
        using var createFolder = await bob.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{folder.Id}/children", new { name = "x" });
        using var getAccess = await bob.GetAsync($"/api/ebyte.fily.files/{folder.Id}/access");

        Assert.Equal((folder.Id, "Read"), (shared.Id, shared.Access));
        Assert.Equal("abc"u8.ToArray(), await bob.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
        Assert.Equal([folder.Id], path.Select(n => n.Id));
        Assert.Equal(HttpStatusCode.Forbidden, createFolder.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, getAccess.StatusCode);
    }

    /// <summary>
    /// A group's write access lets its members upload; the file counts against the folder's owner. A
    /// closer grant for the same group lowers the access below it.
    /// </summary>
    [Fact]
    public async Task GroupGrantsApplyAndTheClosestWins()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob", "legal");
        var adaId = await GetUserIdAsync(ada);
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var archive = await TusTestClient.CreateFolderAsync(ada, projects.Id, "Archive");
        await SetAccessAsync(ada, projects.Id, "Group", "legal", "Write");
        await SetAccessAsync(ada, archive.Id, "Group", "legal", "Read");

        var location = await TusTestClient.CreateUploadAsync(bob, "contract.pdf", 4, projects.Id);
        await TusTestClient.PatchAsync(bob, location, 0, "abcd"u8.ToArray());
        var children = (await bob.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{projects.Id}/children"))!;
        var accessList = (await ada.GetFromJsonAsync<AccessListResponse>($"/api/ebyte.fily.files/{archive.Id}/access"))!;
        var shared = (await bob.GetFromJsonAsync<NodeResponse[]>("/api/ebyte.fily.files/shared"))!;

        var file = Assert.Single(children, n => n.Kind == "File");
        Assert.Equal(adaId, file.OwnerId);
        Assert.Equal("Read", Assert.Single(children, n => n.Kind == "Folder").Access);
        var entry = Assert.Single(accessList.Entries);
        Assert.Equal(("legal", "Read", null), (entry.PrincipalId, entry.AccessLevel, entry.InheritedFromId));
        Assert.Equal(adaId.ToString(), accessList.Owner.PrincipalId);
        Assert.Equal([("Archive", "Read"), ("Projects", "Write")], shared.Select(n => (n.Name, n.Access)));
    }

    /// <summary>The access list shows grants from folders above; removing a grant takes the access away.</summary>
    [Fact]
    public async Task ListsInheritedGrantsAndRemovesGrants()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var bobId = (await GetUserIdAsync(bob)).ToString();
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var design = await TusTestClient.CreateFolderAsync(ada, projects.Id, "Design");
        await SetAccessAsync(ada, projects.Id, "User", bobId, "Manage");

        var inherited = Assert.Single((await bob.GetFromJsonAsync<AccessListResponse>($"/api/ebyte.fily.files/{design.Id}/access"))!.Entries);
        using var removed = await ada.DeleteAsync($"/api/ebyte.fily.files/{projects.Id}/access?principalKind=User&principalId={bobId.ToUpperInvariant()}");
        using var afterRemoval = await bob.GetAsync($"/api/ebyte.fily.files/folders/{design.Id}");

        Assert.Equal(("bob", "Manage", projects.Id), (inherited.Name, inherited.AccessLevel, inherited.InheritedFromId));
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, afterRemoval.StatusCode);
    }

    /// <summary>Grants to unknown people, to the owner and with level None are refused.</summary>
    [Fact]
    public async Task RefusesInvalidGrants()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        var adaId = await GetUserIdAsync(ada);
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");

        foreach (var (principalKind, principalId, accessLevel) in new[] { ("User", Guid.NewGuid().ToString(), "Read"), ("User", adaId.ToString(), "Read"), ("Group", "legal", "None") })
        {
            using var httpResponseMessage = await ada.PutAsJsonAsync($"/api/ebyte.fily.files/{folder.Id}/access", new { principalKind, principalId, accessLevel });
            Assert.Equal(HttpStatusCode.BadRequest, httpResponseMessage.StatusCode);
        }
    }

    /// <summary>Another person's upload does not exist for anyone else, even with its URL.</summary>
    [Fact]
    public async Task HidesUploadsOfOthers()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var location = await TusTestClient.CreateUploadAsync(ada, "a.txt", 3);

        using var httpResponseMessage = await TusTestClient.SendPatchAsync(bob, location, 0, "abc"u8.ToArray());

        Assert.Equal(HttpStatusCode.NotFound, httpResponseMessage.StatusCode);
    }

    /// <summary>A listing marks nodes shared with people and counts what folders hold, leaving out the trash.</summary>
    [Fact]
    public async Task ListsSharingAndItemCounts()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var bobId = await GetUserIdAsync(bob);
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var empty = await TusTestClient.CreateFolderInRootAsync(ada, "Empty");
        foreach (var name in new[] { "a", "b", "c" })
        {
            using var created = await ada.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{projects.Id}/children", new { name });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }
        var trashedNode = (await ada.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{projects.Id}/children"))!.Single(n => n.Name == "c");
        using var deleted = await ada.DeleteAsync($"/api/ebyte.fily.files/{trashedNode.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        await SetAccessAsync(ada, projects.Id, "User", bobId.ToString(), "Read");

        var children = (await TusTestClient.GetRootChildrenAsync(ada)).ToDictionary(n => n.Name);
        Assert.Equal((true, 2), (children["Projects"].HasGrants, children["Projects"].ItemCount));
        Assert.Equal((false, 0), (children["Empty"].HasGrants, children["Empty"].ItemCount));
    }

    /// <summary>Returns the account id of a client's user.</summary>
    internal static async Task<Guid> GetUserIdAsync(HttpClient httpClient)
    {
        return (await httpClient.GetFromJsonAsync<CurrentUserResponse>("/api/me"))!.Id;
    }

    /// <summary>Gives a person or group access to a node and checks that it worked.</summary>
    internal static async Task SetAccessAsync(HttpClient httpClient, Guid nodeId, string principalKind, string principalId, string accessLevel)
    {
        using var httpResponseMessage = await httpClient.PutAsJsonAsync($"/api/ebyte.fily.files/{nodeId}/access", new { principalKind, principalId, accessLevel });
        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
    }
}
