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
        var root = await httpClient.GetFromJsonAsync<NodeResponse>("/api/ebyte.fily.files/folders/root");

        using var created = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{root!.Id}/children", new { name = "Photos" });
        using var duplicate = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{root.Id}/children", new { name = "photos" });
        var children = await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{root.Id}/children");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        await ProblemTests.AssertProblemAsync(duplicate, 409, "files.name-taken");
        var folder = Assert.Single(children!);
        Assert.Equal(("Photos", "Folder"), (folder.Name, folder.Kind));
    }

    /// <summary>Bad names and unknown folders get 400 and 404.</summary>
    [Fact]
    public async Task RefusesBadNamesAndUnknownFolders()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var root = await httpClient.GetFromJsonAsync<NodeResponse>("/api/ebyte.fily.files/folders/root");

        using var badName = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{root!.Id}/children", new { name = "a/b" });
        using var unknown = await httpClient.GetAsync($"/api/ebyte.fily.files/folders/{Guid.NewGuid()}/children");

        var fieldProblem = Assert.Single((await ProblemTests.AssertProblemAsync(badName, 400, "fily.invalid-input")).GetProperty("errors").EnumerateArray());
        Assert.Equal(("name", "files.name-characters"), (fieldProblem.GetProperty("field").GetString(), fieldProblem.GetProperty("code").GetString()));
        await ProblemTests.AssertProblemAsync(unknown, 404, "fily.not-found");
    }
}
