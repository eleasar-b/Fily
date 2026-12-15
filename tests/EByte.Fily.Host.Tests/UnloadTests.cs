using System.Net;
using System.Net.Http.Json;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>The files plug-in can be unloaded completely after it served requests.</summary>
public sealed class UnloadTests
{
    /// <summary>
    /// After an upload, a listing, a share link opened with its password, a search and a thumbnail, unloading the files
    /// plug-in frees it and its API is gone.
    /// </summary>
    [Fact]
    public async Task UnloadsTheFilesPluginAfterUse()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.Thumbnails);
        using var httpClient = filyTestServer.CreateClient();
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.txt", 3);
        await TusTestClient.PatchAsync(httpClient, location, 0, "abc"u8.ToArray());
        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));

        // Every response is disposed: an undisposed TestServer response keeps its request, and so the plug-in, alive.
        using (var createLink = await httpClient.PutAsJsonAsync($"/api/ebyte.fily.files/{file.Id}/link", new { passwordRequired = true, password = "pw" }))
        {
            Assert.Equal(HttpStatusCode.OK, createLink.StatusCode);
        }

        var link = (await httpClient.GetFromJsonAsync<ShareLinkResponse>($"/api/ebyte.fily.files/{file.Id}/link"))!;
        using (var unlock = await httpClient.PostAsJsonAsync($"{link.Api}/unlock", new { password = "pw" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, unlock.StatusCode);
        }

        // Copy, rename, delete and the trash: the copy goes to the trash and comes back.
        await FileOperationTests.CopyAsync(httpClient, file.Id, file.ParentId!.Value);
        using (var renamed = await httpClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{file.Id}", new { name = "b.txt" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
        }

        // Errors carry problem types that the plug-in declares; the host must not keep them.
        using (var badName = await httpClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{file.Id}", new { name = "a/b" }))
        using (var badUpload = await httpClient.SendAsync(TusTestClient.CreateUploadRequest("a/b", 1, null)))
        {
            await ProblemTests.AssertProblemAsync(badName, 400, "fily.invalid-input");
            await ProblemTests.AssertProblemAsync(badUpload, 400, "fily.invalid-input");
        }

        await FileOperationTests.DeleteAsync(httpClient, file.Id);
        Assert.Single((await httpClient.GetFromJsonAsync<TrashItemResponse[]>("/api/ebyte.fily.files/trash"))!);
        using (var restored = await httpClient.PostAsync($"/api/ebyte.fily.files/trash/{file.Id}/restore", null))
        {
            Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);
        }

        Assert.NotEmpty((await httpClient.GetFromJsonAsync<SearchResultResponse[]>("/api/search?q=txt"))!);

        // The files plug-in asked the thumbnails plug-in's generator: it must still unload.
        var image = await FileOperationTests.UploadAsync(httpClient, file.ParentId, "photo.png", TestImages.Png600By400);
        using (var thumbnail = await httpClient.GetAsync($"/api/ebyte.fily.files/{image.Id}/thumbnail"))
        {
            Assert.Equal(HttpStatusCode.OK, thumbnail.StatusCode);
        }

        // The test server finishes a request on this thread, so this method can run on top of the
        // stack frames of the request that just ended; they would keep the plug-in alive.
        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("EByte.Fily.Files");

        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
        using var httpResponseMessage = await httpClient.GetAsync("/api/ebyte.fily.files/folders/root");
        Assert.Equal(HttpStatusCode.NotFound, httpResponseMessage.StatusCode);
        Assert.Empty((await httpClient.GetFromJsonAsync<SearchResultResponse[]>("/api/search?q=txt"))!);
    }

    /// <summary>With PostgreSQL, share links in the plug-in's data store keep nothing of the plug-in after unloading.</summary>
    [PostgreSqlFact]
    public async Task UnloadsTheFilesPluginAfterUsingItsDataStoreInPostgreSql()
    {
        var workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;
        try
        {
            var pluginDirectory = TestPlugins.CopyTo(Path.Combine(workDirectory, "plugins"), TestPlugins.PostgreSql, TestPlugins.Files);
            var settings = new Dictionary<string, string> { ["Fily:PostgreSql:ConnectionString"] = PostgreSqlFactAttribute.ConnectionString ?? string.Empty };
            await using var filyTestServer = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: true);
            using var httpClient = TestUsers.CreateClient(filyTestServer, "unload-" + Guid.NewGuid().ToString("N"));
            var folder = await TusTestClient.CreateFolderInRootAsync(httpClient, "Linked");
            using (var createLink = await httpClient.PutAsJsonAsync($"/api/ebyte.fily.files/{folder.Id}/link", new { passwordRequired = false }))
            {
                Assert.Equal(HttpStatusCode.OK, createLink.StatusCode);
            }

            Assert.Single((await httpClient.GetFromJsonAsync<ShareLinkOverviewResponse[]>("/api/ebyte.fily.files/links"))!);
            Assert.Single((await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{folder.ParentId}/children"))!);

            await Task.Yield();
            var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("EByte.Fily.Files");

            Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
        }
        finally
        {
            Directory.Delete(workDirectory, recursive: true);
        }
    }
}
