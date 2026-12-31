using System.Net.Http.Json;
using System.Text.Json;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// Roles on the plug-ins page: what each plug-in provides and needs, read from its files, the roles
/// view, and the blob store the role setting did not pick staying switched off.
/// </summary>
public sealed class RoleAdminTests : IDisposable
{
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>Two blob stores: the one the setting picks runs, the other stays off and says why.</summary>
    [Fact]
    public async Task SwitchesOffTheBlobStoreTheSettingDidNotPick()
    {
        await using var filyTestServer = Pod();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var plugins = await GetPluginsAsync(admin);

        var s3Blobs = plugins["EByte.Fily.BlobStore.S3"];
        Assert.False(IsLoaded(filyTestServer, "EByte.Fily.BlobStore.S3"));
        Assert.True(IsLoaded(filyTestServer, "EByte.Fily.BlobStore.FileSystem"));
        Assert.False(s3Blobs.GetProperty("loaded").GetBoolean());
        Assert.Contains("Fily__Roles__Fily__BlobStore", s3Blobs.GetProperty("inactiveReason").GetString(), StringComparison.Ordinal);
        Assert.Equal(JsonValueKind.Null, plugins["EByte.Fily.BlobStore.FileSystem"].GetProperty("inactiveReason").ValueKind);
        Assert.Equal(["Fily.BlobStore"], s3Blobs.GetProperty("provides").EnumerateArray().Select(r => r.GetProperty("key").GetString()));
    }

    /// <summary>The Files plug-in's needs come from its constructors, with the plug-ins that fill them, and its technical details from its folder.</summary>
    [Fact]
    public async Task ShowsWhatAPluginProvidesAndNeeds()
    {
        await using var filyTestServer = Pod();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var files = (await GetPluginsAsync(admin))["EByte.Fily.Files"];

        var needs = files.GetProperty("needs").EnumerateArray().ToDictionary(n => n.GetProperty("key").GetString()!);
        Assert.Equal("Required", needs["Fily.MetadataStore"].GetProperty("kind").GetString());
        Assert.Equal("ExactlyOne", needs["Fily.BlobStore"].GetProperty("cardinality").GetString());
        Assert.Equal(["EByte.Fily.BlobStore.FileSystem"], needs["Fily.BlobStore"].GetProperty("providedBy").EnumerateArray().Select(p => p.GetProperty("key").GetString()));
        Assert.True(needs.ContainsKey("Fily.PluginData"));
        Assert.Contains("Fily.Search", files.GetProperty("provides").EnumerateArray().Select(r => r.GetProperty("key").GetString()));
        var technical = files.GetProperty("technical");
        Assert.Equal("EByte.Fily.Plugins.Files.dll", technical.GetProperty("mainAssembly").GetString());
        Assert.Equal(".NET 11", technical.GetProperty("targetFramework").GetString());
        Assert.Contains("EByte.Fily.Contracts", technical.GetProperty("contractsUsed").EnumerateArray().Select(c => c.GetProperty("name").GetString()));
    }

    /// <summary>The roles view lists every role with who provides and needs it.</summary>
    [Fact]
    public async Task ListsTheRoles()
    {
        await using var filyTestServer = Pod();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var roles = (await admin.GetFromJsonAsync<JsonElement[]>("/api/admin/plugins/roles"))!.ToDictionary(r => r.GetProperty("key").GetString()!);

        Assert.Equal("Fily.MetadataStore", roles.Keys.First());
        var blobStore = roles["Fily.BlobStore"];
        var providers = blobStore.GetProperty("providedBy").EnumerateArray().ToDictionary(p => p.GetProperty("key").GetString()!);
        Assert.True(providers["EByte.Fily.BlobStore.FileSystem"].GetProperty("active").GetBoolean());
        Assert.False(providers["EByte.Fily.BlobStore.S3"].GetProperty("active").GetBoolean());
        Assert.Contains("Fily__Roles__Fily__BlobStore", providers["EByte.Fily.BlobStore.S3"].GetProperty("note").GetString(), StringComparison.Ordinal);
        Assert.Contains("EByte.Fily.Files", blobStore.GetProperty("neededBy").EnumerateArray().Select(n => n.GetProperty("key").GetString()));
        Assert.False(blobStore.GetProperty("missing").GetBoolean());
        Assert.Equal("Any", roles["Fily.Search"].GetProperty("cardinality").GetString());
    }

    /// <summary>A plug-in defines a role on its own contract: the roles view lists it, and the plug-in that needs it goes along on unload.</summary>
    [Fact]
    public async Task ShowsARoleAPluginDefines()
    {
        await using var filyTestServer = Pod(extraPlugins: [TestPlugins.Relay, TestPlugins.RelayUser]);
        filyTestServer.CreateClient().Dispose();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var roles = (await admin.GetFromJsonAsync<JsonElement[]>("/api/admin/plugins/roles"))!.ToDictionary(r => r.GetProperty("key").GetString()!);
        var relay = roles["Test.Relay"];
        Assert.Equal("EByte.Fily.Tests.Relay", relay.GetProperty("definedBy").GetProperty("key").GetString());
        Assert.Equal("ExactlyOne", relay.GetProperty("cardinality").GetString());
        Assert.Equal("Passes text on, for tests.", relay.GetProperty("description").GetString());
        Assert.True(Assert.Single(relay.GetProperty("providedBy").EnumerateArray()).GetProperty("active").GetBoolean());
        var needer = Assert.Single(relay.GetProperty("neededBy").EnumerateArray());
        Assert.Equal(("EByte.Fily.Tests.RelayUser", "Required"), (needer.GetProperty("key").GetString(), needer.GetProperty("kind").GetString()));
        Assert.False(relay.GetProperty("missing").GetBoolean());

        var plugins = await GetPluginsAsync(admin);
        Assert.True(IsLoaded(filyTestServer, "EByte.Fily.Tests.RelayUser"));
        var dependent = Assert.Single(plugins["EByte.Fily.Tests.Relay"].GetProperty("dependents").EnumerateArray());
        Assert.Equal(("EByte.Fily.Tests.RelayUser", "Relay"), (dependent.GetProperty("key").GetString(), dependent.GetProperty("role").GetString()));
    }

    /// <summary>Without a running provider, only the plug-in that needs the role stays off; Fily starts.</summary>
    [Fact]
    public async Task KeepsOnlyThePluginOffWhoseRoleHasNoProvider()
    {
        await using var filyTestServer = Pod(new Dictionary<string, string> { ["Fily:Plugins:Disabled"] = "EByte.Fily.Tests.Relay" }, TestPlugins.Relay, TestPlugins.RelayUser);
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var plugins = await GetPluginsAsync(admin);

        Assert.False(IsLoaded(filyTestServer, "EByte.Fily.Tests.RelayUser"));
        Assert.True(IsLoaded(filyTestServer, "EByte.Fily.Files"));
        Assert.Equal(["EByte.Fily.Tests.Relay"], plugins["EByte.Fily.Tests.RelayUser"].GetProperty("blockedBy").EnumerateArray().Select(b => b.GetProperty("key").GetString()));
    }

    /// <summary>A role setting that names no plug-in that provides the role stops the start, also for a role a plug-in defines.</summary>
    [Fact]
    public async Task StopsTheStartWhenARoleSettingNamesNoProvider()
    {
        await using var filyTestServer = Pod(new Dictionary<string, string> { ["Fily:Roles:Test:Relay"] = "EByte.Fily.Nothing" }, TestPlugins.Relay, TestPlugins.RelayUser);

        var invalidOperationException = Assert.Throws<InvalidOperationException>(() => filyTestServer.CreateClient());

        Assert.StartsWith("Fily cannot start:", invalidOperationException.Message);
        Assert.Contains("Fily__Roles__Test__Relay", invalidOperationException.Message, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static bool IsLoaded(FilyTestServer filyTestServer, string pluginKey)
    {
        return filyTestServer.Services.GetRequiredService<PluginHost>().IsLoaded(pluginKey);
    }

    private static async Task<Dictionary<string, JsonElement>> GetPluginsAsync(HttpClient admin)
    {
        var plugins = await admin.GetFromJsonAsync<JsonElement[]>("/api/admin/plugins");
        return plugins!.ToDictionary(p => p.GetProperty("key").GetString()!);
    }

    private FilyTestServer Pod(Dictionary<string, string>? extraSettings = null, params string[] extraPlugins)
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), [TestPlugins.Settings, TestPlugins.Files, TestPlugins.FileSystemBlobs, TestPlugins.S3Blobs, .. extraPlugins]);
        var settings = new Dictionary<string, string>
        {
            ["Fily:FileSystemBlobs:RootPath"] = Path.Combine(_workDirectory, "blobs"),
            ["Fily:S3Blobs:Bucket"] = "fily",
            ["Fily:S3Blobs:ServiceUrl"] = "http://localhost:1",
        };
        foreach (var (key, value) in extraSettings ?? [])
        {
            settings[key] = value;
        }

        return new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: true, fakeBlobs: false);
    }
}
