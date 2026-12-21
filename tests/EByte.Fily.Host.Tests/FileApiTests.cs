using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the folder API.</summary>
public sealed class FileApiTests
{
    /// <summary>A new folder shows up in its parent; a second one with the same name is refused.</summary>
    [Fact]
    public async Task CreatesAndListsFolders()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var root = await httpClient.GetFromJsonAsync<NodeResponse>("/api/files/folders/root");

        using var created = await httpClient.PostAsJsonAsync($"/api/files/folders/{root!.Id}/children", new { name = "Photos" });
        using var duplicate = await httpClient.PostAsJsonAsync($"/api/files/folders/{root.Id}/children", new { name = "photos" });
        var children = await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/files/folders/{root.Id}/children");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var folder = Assert.Single(children!);
        Assert.Equal(("Photos", "Folder"), (folder.Name, folder.Kind));
    }

    /// <summary>Bad names and unknown folders get 400 and 404.</summary>
    [Fact]
    public async Task RefusesBadNamesAndUnknownFolders()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var root = await httpClient.GetFromJsonAsync<NodeResponse>("/api/files/folders/root");

        using var badName = await httpClient.PostAsJsonAsync($"/api/files/folders/{root!.Id}/children", new { name = "a/b" });
        using var unknown = await httpClient.GetAsync($"/api/files/folders/{Guid.NewGuid()}/children");

        Assert.Equal(HttpStatusCode.BadRequest, badName.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }
}
