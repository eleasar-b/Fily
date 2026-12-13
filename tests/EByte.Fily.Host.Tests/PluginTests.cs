using System.Net.Http.Json;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Uploads through the real plug-ins, loaded by Splicer from <c>artifacts/plugins</c>.</summary>
public sealed class PluginTests : IDisposable
{
    private const string FileSystemBlobs = "EByte.Fily.Plugins.FileSystemBlobs";
    private const string PostgreSql = "EByte.Fily.Plugins.PostgreSql";

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>The file system blob store keeps the parts of an upload and serves the finished file.</summary>
    [Fact]
    public async Task UploadsWithTheFileSystemBlobStore()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(FileSystemBlobs), Settings(), fakeMetadataAndLeases: true, fakeBlobs: false);
        using var httpClient = filyTestServer.CreateClient();
        var content = TusTestClient.RandomBytes(300_000);

        var location = await TusTestClient.CreateUploadAsync(httpClient, "video.mp4", content.Length);
        await TusTestClient.PatchAsync(httpClient, location, 0, content[..100_000]);
        await TusTestClient.PatchAsync(httpClient, location, 100_000, content[100_000..]);

        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal(content, await httpClient.GetByteArrayAsync($"/api/files/{file.Id}/content"));
    }

    /// <summary>
    /// Two pods share PostgreSQL and the blob folder: an upload started on one finishes on the other,
    /// and both see the file.
    /// </summary>
    [PostgreSqlFact]
    public async Task ContinuesAnUploadOnAnotherPod()
    {
        var pluginDirectory = PluginDirectory(FileSystemBlobs, PostgreSql);
        using var firstPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        using var secondPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        using var firstClient = firstPod.CreateClient();
        using var secondClient = secondPod.CreateClient();
        var content = TusTestClient.RandomBytes(200_000);
        var folder = await TusTestClient.CreateFolderInRootAsync(firstClient, "test-" + Guid.NewGuid().ToString("N"));

        var location = await TusTestClient.CreateUploadAsync(firstClient, "data.bin", content.Length, folder.Id);
        await TusTestClient.PatchAsync(firstClient, location, 0, content[..50_000]);
        Assert.Equal(50_000, await TusTestClient.HeadOffsetAsync(secondClient, location));
        await TusTestClient.PatchAsync(secondClient, location, 50_000, content[50_000..]);

        var file = Assert.Single((await firstClient.GetFromJsonAsync<NodeDto[]>($"/api/folders/{folder.Id}/children"))!);
        Assert.Equal(("data.bin", content.Length), (file.Name, file.Size));
        Assert.Equal(content, await firstClient.GetByteArrayAsync($"/api/files/{file.Id}/content"));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private Dictionary<string, string> Settings()
    {
        return new Dictionary<string, string>
        {
            ["Fily:FileSystemBlobs:RootPath"] = Path.Combine(_workDirectory, "blobs"),
            ["Fily:PostgreSql:ConnectionString"] = PostgreSqlFactAttribute.ConnectionString ?? string.Empty,
        };
    }

    private string PluginDirectory(params string[] pluginNames)
    {
        // Copy only the plug-ins a test needs out of the folder all plug-ins deploy to.
        var repositoryRoot = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(repositoryRoot.FullName, "Fily.slnx")))
        {
            repositoryRoot = repositoryRoot.Parent!;
        }

        var pluginDirectory = Path.Combine(_workDirectory, "plugins");
        foreach (var pluginName in pluginNames)
        {
            var source = Path.Combine(repositoryRoot.FullName, "artifacts", "plugins", pluginName);
            var target = Directory.CreateDirectory(Path.Combine(pluginDirectory, pluginName)).FullName;
            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            }
        }

        return pluginDirectory;
    }
}
