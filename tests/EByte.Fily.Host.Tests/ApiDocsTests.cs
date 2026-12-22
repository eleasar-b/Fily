using System.Net;
using System.Text.Json;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// The API documentation plug-in: the OpenAPI document describes the host's and the loaded plug-ins'
/// endpoints, follows plug-ins that are unloaded, and keeps no plug-in in memory, itself included.
/// </summary>
public sealed class ApiDocsTests : IDisposable
{
    private const string DocumentPath = "/api/apidocs/openapi.json";

    private readonly string _pluginDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>The document holds the host's endpoints and those of the files plug-in, and not its own.</summary>
    [Fact]
    public async Task DescribesTheHostAndThePlugins()
    {
        await using var filyTestServer = Server();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var paths = await GetPathsAsync(admin);

        Assert.Contains("/api/me", paths);
        Assert.Contains("/api/admin/plugins", paths);
        Assert.Contains("/api/files/folders/root", paths);
        Assert.DoesNotContain(DocumentPath, paths);
        Assert.DoesNotContain(paths, p => p.StartsWith("/apps/", StringComparison.Ordinal));
    }

    /// <summary>The host's endpoints share one section, "Fily"; a plug-in's endpoints are not in it.</summary>
    [Fact]
    public async Task GroupsTheHostUnderFily()
    {
        await using var filyTestServer = Server();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        using var httpResponseMessage = await admin.GetAsync(DocumentPath);
        using var jsonDocument = JsonDocument.Parse(await httpResponseMessage.Content.ReadAsStringAsync());
        var paths = jsonDocument.RootElement.GetProperty("paths");

        Assert.Equal(["Fily"], TagsOf(paths, "/api/me"));
        Assert.Equal(["Fily"], TagsOf(paths, "/api/admin/plugins"));
        Assert.DoesNotContain("Fily", TagsOf(paths, "/api/files/folders/root"));
    }

    /// <summary>People who are not administrators get no document.</summary>
    [Fact]
    public async Task IsForAdministratorsOnly()
    {
        await using var filyTestServer = Server();
        using var user = TestUsers.CreateClient(filyTestServer, "alice");

        using var httpResponseMessage = await user.GetAsync(DocumentPath);

        Assert.Equal(HttpStatusCode.Forbidden, httpResponseMessage.StatusCode);
    }

    /// <summary>
    /// After a document was built, the files plug-in unloads completely and leaves the next document;
    /// then the API documentation plug-in unloads completely too.
    /// </summary>
    [Fact]
    public async Task FollowsUnloadedPluginsAndUnloadsItself()
    {
        await using var filyTestServer = Server();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        var pluginHost = filyTestServer.Services.GetRequiredService<PluginHost>();
        Assert.Contains("/api/files/folders/root", await GetPathsAsync(admin));

        // The test server finishes a request on this thread; its stack frames would keep the plug-in alive.
        await Task.Yield();
        var filesUnloadResult = pluginHost.Unload("Files");

        Assert.True(filesUnloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, filesUnloadResult.DiagnoseLeaks()));
        var paths = await GetPathsAsync(admin);
        Assert.DoesNotContain(paths, p => p.StartsWith("/api/files", StringComparison.Ordinal));
        Assert.Contains("/api/me", paths);

        await Task.Yield();
        var apiDocsUnloadResult = pluginHost.Unload("ApiDocs");

        Assert.True(apiDocsUnloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, apiDocsUnloadResult.DiagnoseLeaks()));
        using var httpResponseMessage = await admin.GetAsync(DocumentPath);
        Assert.Equal(HttpStatusCode.NotFound, httpResponseMessage.StatusCode);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_pluginDirectory, recursive: true);
    }

    private static async Task<List<string>> GetPathsAsync(HttpClient httpClient)
    {
        // Disposed: an undisposed test server response keeps its request, and so the plug-ins, alive.
        using var httpResponseMessage = await httpClient.GetAsync(DocumentPath);
        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        using var jsonDocument = JsonDocument.Parse(await httpResponseMessage.Content.ReadAsStringAsync());
        Assert.StartsWith("3.1", jsonDocument.RootElement.GetProperty("openapi").GetString(), StringComparison.Ordinal);
        return jsonDocument.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToList();
    }

    private static List<string?> TagsOf(JsonElement paths, string path)
    {
        return paths.GetProperty(path).GetProperty("get").GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ToList();
    }

    private FilyTestServer Server()
    {
        return new FilyTestServer(TestPlugins.CopyTo(_pluginDirectory, TestPlugins.Files, TestPlugins.ApiDocs), new Dictionary<string, string>(), true, true);
    }
}
