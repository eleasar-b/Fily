using System.Net;
using System.Text.Json;
using EByte.Fily.Contracts.Problems;
using EByte.Splicer;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// The API documentation plug-in: the OpenAPI document describes the host's and the loaded plug-ins'
/// endpoints, follows plug-ins that are unloaded, and keeps no plug-in in memory, itself included.
/// </summary>
public sealed class ApiDocsTests : IDisposable
{
    private const string DocumentPath = "/api/ebyte.fily.apidocs/openapi.json";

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
        Assert.Contains("/api/ebyte.fily.files/folders/root", paths);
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
        Assert.DoesNotContain("Fily", TagsOf(paths, "/api/ebyte.fily.files/folders/root"));
    }

    /// <summary>An operation lists the codes its action declares and those every action may answer with, and no others.</summary>
    [Fact]
    public async Task ListsTheProblemCodes()
    {
        await using var filyTestServer = Server();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        using var httpResponseMessage = await admin.GetAsync(DocumentPath);
        using var jsonDocument = JsonDocument.Parse(await httpResponseMessage.Content.ReadAsStringAsync());
        var paths = jsonDocument.RootElement.GetProperty("paths");

        var createFolder = FailureOf(paths, "/api/ebyte.fily.files/folders/{folderId}/children", "post");
        var createFolderCodes = createFolder.GetProperty("description").GetString();
        var childrenCodes = FailureOf(paths, "/api/ebyte.fily.files/folders/{folderId}/children", "get").GetProperty("description").GetString();
        var publicShareCodes = FailureOf(paths, "/api/ebyte.fily.files/public/{token}", "get").GetProperty("description").GetString();
        var groupsCodes = FailureOf(paths, "/api/admin/groups", "get").GetProperty("description").GetString();

        Assert.Contains("| 409 | `files.name-taken` | This name is already taken. Choose another one. |", createFolderCodes, StringComparison.Ordinal);
        Assert.Contains("`fily.unexpected`", createFolderCodes, StringComparison.Ordinal);
        Assert.DoesNotContain("`files.into-itself`", createFolderCodes, StringComparison.Ordinal);
        Assert.Contains("`fily.not-found`", childrenCodes, StringComparison.Ordinal);
        Assert.DoesNotContain("`files.", childrenCodes, StringComparison.Ordinal);
        Assert.Contains("`fily.sign-in-required`", childrenCodes, StringComparison.Ordinal);
        Assert.Contains("`files.link-not-found`", publicShareCodes, StringComparison.Ordinal);
        Assert.DoesNotContain("`fily.sign-in-required`", publicShareCodes, StringComparison.Ordinal);
        // Declared on the controller, for all its actions.
        Assert.Contains("`fily.forbidden`", groupsCodes, StringComparison.Ordinal);
        Assert.DoesNotContain("`fily.not-found`", groupsCodes, StringComparison.Ordinal);
        Assert.Equal("#/components/schemas/FilyProblem", createFolder.GetProperty("content").GetProperty("application/problem+json").GetProperty("schema").GetProperty("$ref").GetString());
        Assert.True(jsonDocument.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("FilyProblem").GetProperty("properties").TryGetProperty("code", out _));
    }

    /// <summary>Every declared name is an error of the class it is declared with; the compiler does not check that.</summary>
    [Fact]
    public async Task DeclaredProblemsExist()
    {
        await using var filyTestServer = Server();
        var producesProblemsAttributes = filyTestServer.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .SelectMany(a => a.EndpointMetadata.OfType<ProducesProblemsAttribute>());

        Assert.All(producesProblemsAttributes, p => Assert.Equal(p.Names.Count, p.GetProblemTypes().Count()));
    }

    /// <summary>Every code exists once and starts with its owner: <c>fily</c> for the host, else the plug-in's key.</summary>
    [Fact]
    public void ProblemCodesAreUniqueAndNameTheirOwner()
    {
        using var filyTestServer = Server();
        var problemTypes = filyTestServer.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .SelectMany(a => a.EndpointMetadata.OfType<ProducesProblemsAttribute>())
            .Select(p => p.Problems)
            .Append(typeof(FilyProblems))
            .Distinct()
            .SelectMany(p => p.GetFields().Select(f => (Owner: OwnerOf(p), ((ProblemType)f.GetValue(null)!).Code)))
            .ToList();

        Assert.Equal(["files", "fily", "settings"], problemTypes.Select(p => p.Owner).Distinct().Order(StringComparer.Ordinal));
        Assert.All(problemTypes, p => Assert.StartsWith(p.Owner + ".", p.Code, StringComparison.Ordinal));
        Assert.Equal(problemTypes.Count, problemTypes.Select(p => p.Code).Distinct().Count());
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
        Assert.Contains("/api/ebyte.fily.files/folders/root", await GetPathsAsync(admin));

        // The test server finishes a request on this thread; its stack frames would keep the plug-in alive.
        await Task.Yield();
        var filesUnloadResult = pluginHost.Unload("EByte.Fily.Files");

        Assert.True(filesUnloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, filesUnloadResult.DiagnoseLeaks()));
        var paths = await GetPathsAsync(admin);
        Assert.DoesNotContain(paths, p => p.StartsWith("/api/ebyte.fily.files", StringComparison.Ordinal));
        Assert.Contains("/api/me", paths);

        await Task.Yield();
        var apiDocsUnloadResult = pluginHost.Unload("EByte.Fily.ApiDocs");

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

    private static JsonElement FailureOf(JsonElement paths, string path, string method)
    {
        return paths.GetProperty(path).GetProperty(method).GetProperty("responses").GetProperty("default");
    }

    private static string OwnerOf(Type problems)
    {
        const string PluginPrefix = "EByte.Fily.Plugins.";
        var assemblyName = problems.Assembly.GetName().Name!;
        return assemblyName.StartsWith(PluginPrefix, StringComparison.Ordinal) ? assemblyName[PluginPrefix.Length..].ToLowerInvariant() : "fily";
    }

    private FilyTestServer Server()
    {
        return new FilyTestServer(TestPlugins.CopyTo(_pluginDirectory, TestPlugins.Files, TestPlugins.Settings, TestPlugins.ApiDocs), new Dictionary<string, string>(), true, true);
    }
}
