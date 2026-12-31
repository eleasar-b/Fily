using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EByte.Splicer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// The plug-ins page's API: the installed plug-ins with their state on every pod, and unloading,
/// loading and reloading a feature plug-in on every pod, with the guards that keep Fily usable.
/// </summary>
public sealed class PluginAdminTests : IDisposable
{
    private const string EchoKey = "EByte.Fily.Tests.EventEcho";
    private const string EchoId = "7c3e9a51-2d84-4f6b-a0e7-5b19c8d2f463";
    private const string SettingsId = "5d1f8b3e-7a24-4c69-9e0b-2f6a4c8d1e75";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>The list holds every plug-in with its metadata, stage and the state each pod reports.</summary>
    [Fact]
    public async Task ListsThePluginsWithTheirState()
    {
        await using var filyTestServer = Pod();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var plugins = await WaitForAsync(admin, p => p[EchoId].GetProperty("instances").GetArrayLength() == 1);

        var echo = plugins[EchoId];
        Assert.Equal(EchoKey, echo.GetProperty("key").GetString());
        Assert.Equal("Event echo, for tests", echo.GetProperty("name").GetString());
        Assert.Equal("EByte", echo.GetProperty("authors").GetString());
        Assert.Equal("Feature", echo.GetProperty("stage").GetString());
        Assert.True(echo.GetProperty("loaded").GetBoolean());
        Assert.Equal("Loaded", echo.GetProperty("instances")[0].GetProperty("state").GetString());
        Assert.Equal("Infrastructure", plugins[SettingsId].GetProperty("stage").GetString());
        Assert.Equal(JsonValueKind.Null, echo.GetProperty("lockedBy").ValueKind);
    }

    /// <summary>Only administrators see and change plug-ins.</summary>
    [Fact]
    public async Task IsForAdministratorsOnly()
    {
        await using var filyTestServer = Pod();
        using var user = TestUsers.CreateClient(filyTestServer, "alice");

        using var listResponse = await user.GetAsync("/api/admin/plugins");
        using var unloadResponse = await user.PostAsync($"/api/admin/plugins/{EchoId}/unload", null);

        Assert.Equal(HttpStatusCode.Forbidden, listResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unloadResponse.StatusCode);
    }

    /// <summary>The deployment can switch off an infrastructure plug-in it does not use, such as the S3 blob store.</summary>
    [Fact]
    public async Task LeavesOutInfrastructurePluginsTheDeploymentSwitchesOff()
    {
        await using var filyTestServer = Pod(extraSettings: new Dictionary<string, string> { ["Fily:Plugins:Disabled"] = "EByte.Fily.BlobStore.S3" }, extraPlugins: TestPlugins.S3Blobs);
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var plugins = await WaitForAsync(admin, p => p.Values.Any(v => v.GetProperty("key").GetString() == "EByte.Fily.BlobStore.S3" && v.GetProperty("instances").GetArrayLength() == 1));

        var s3Blobs = plugins.Values.Single(v => v.GetProperty("key").GetString() == "EByte.Fily.BlobStore.S3");
        Assert.False(IsLoaded(filyTestServer, "EByte.Fily.BlobStore.S3"));
        Assert.Equal("Infrastructure", s3Blobs.GetProperty("stage").GetString());
        Assert.False(s3Blobs.GetProperty("loaded").GetBoolean());
        Assert.Equal("--Fily:Plugins:Disabled", s3Blobs.GetProperty("lockedBy").GetString());
        Assert.Equal("Unloaded", s3Blobs.GetProperty("instances")[0].GetProperty("state").GetString());
        Assert.True(IsLoaded(filyTestServer, EchoKey));
    }

    /// <summary>The search finds installed plug-ins for administrators only, and opens the Plug-ins page filtered to them.</summary>
    [Fact]
    public async Task SearchFindsPluginsForAdministratorsOnly()
    {
        await using var filyTestServer = Pod();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        using var user = TestUsers.CreateClient(filyTestServer, "alice");

        using var adminDocument = JsonDocument.Parse(await admin.GetStringAsync("/api/search?q=event%20ECHO"));
        using var userDocument = JsonDocument.Parse(await user.GetStringAsync("/api/search?q=event%20ECHO"));

        var found = Assert.Single(adminDocument.RootElement.EnumerateArray(), r => r.GetProperty("type").GetString() == "plugin");
        Assert.Equal("Event echo, for tests", found.GetProperty("title").GetString());
        Assert.Equal($"/admin/plugins?q={EchoKey}", found.GetProperty("url").GetString());
        Assert.DoesNotContain(userDocument.RootElement.EnumerateArray(), r => r.GetProperty("type").GetString() == "plugin");
    }

    /// <summary>
    /// Unloading on one pod unloads the plug-in on every pod and frees its memory, a new pod starts
    /// without it, and loading and reloading reach every pod too.
    /// </summary>
    [Fact]
    public async Task UnloadsLoadsAndReloadsOnEveryPod()
    {
        await using var firstPod = Pod();
        await using var secondPod = Pod(firstPod);
        using var admin = TestUsers.CreateClient(firstPod, "root", TestUsers.AdminGroup);
        await WaitForAsync(admin, p => p[EchoId].GetProperty("instances").GetArrayLength() == 2);

        using (var unloadResponse = await admin.PostAsync($"/api/admin/plugins/{EchoId}/unload", null))
        {
            Assert.Equal(HttpStatusCode.Accepted, unloadResponse.StatusCode);
        }

        var plugins = await WaitForAsync(admin, p => AllInstances(p[EchoId], "Unloaded", 2));
        Assert.False(plugins[EchoId].GetProperty("loaded").GetBoolean());
        Assert.False(IsLoaded(secondPod, EchoKey));
        await using (var thirdPod = Pod(firstPod))
        {
            Assert.False(IsLoaded(thirdPod, EchoKey));
        }

        using (var loadResponse = await admin.PostAsync($"/api/admin/plugins/{EchoId}/load", null))
        {
            Assert.Equal(HttpStatusCode.Accepted, loadResponse.StatusCode);
        }

        await WaitForAsync(admin, p => AllInstances(p[EchoId], "Loaded", 2));
        Assert.True(IsLoaded(secondPod, EchoKey));

        var reloaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        secondPod.Services.GetRequiredService<PluginHost>().PluginLoaded += (_, e) =>
        {
            if (e.Plugin.Key == EchoKey)
            {
                reloaded.TrySetResult();
            }
        };
        using (var reloadResponse = await admin.PostAsync($"/api/admin/plugins/{EchoId}/reload", null))
        {
            Assert.Equal(HttpStatusCode.Accepted, reloadResponse.StatusCode);
        }

        await reloaded.Task.WaitAsync(_timeout);
        plugins = await WaitForAsync(admin, p => AllInstances(p[EchoId], "Loaded", 2) && p[EchoId].GetProperty("instances").EnumerateArray().All(i => i.GetProperty("generation").GetInt64() == p[EchoId].GetProperty("generation").GetInt64()));
        Assert.Equal(3, plugins[EchoId].GetProperty("generation").GetInt64());
    }

    /// <summary>The PostgreSQL plug-in keeps the states and its event bus carries the change to every pod.</summary>
    [PostgreSqlFact]
    public async Task UnloadsOnEveryPodWithPostgreSql()
    {
        await using var firstPod = PostgreSqlPod();
        await using var secondPod = PostgreSqlPod();
        using var admin = TestUsers.CreateClient(firstPod, "root", TestUsers.AdminGroup);
        var firstName = firstPod.Services.GetRequiredService<IConfiguration>()["Fily:InstanceName"];
        var secondName = secondPod.Services.GetRequiredService<IConfiguration>()["Fily:InstanceName"];
        try
        {
            using (var unloadResponse = await admin.PostAsync($"/api/admin/plugins/{EchoId}/unload", null))
            {
                Assert.Equal(HttpStatusCode.Accepted, unloadResponse.StatusCode);
            }

            await WaitForAsync(admin, p => OnInstances(p[EchoId], "Unloaded", firstName!, secondName!));
            Assert.False(IsLoaded(secondPod, EchoKey));
        }
        finally
        {
            // The database outlives the test; leave the plug-in loaded for the next run.
            using var loadResponse = await admin.PostAsync($"/api/admin/plugins/{EchoId}/load", null);
        }

        await WaitForAsync(admin, p => OnInstances(p[EchoId], "Loaded", firstName!, secondName!));
    }

    /// <summary>Infrastructure plug-ins and plug-ins the deployment switches off cannot be changed.</summary>
    [Fact]
    public async Task RefusesInfrastructureAndLockedPlugins()
    {
        await using var filyTestServer = Pod(extraSettings: new Dictionary<string, string> { ["Fily:Plugins:Disabled"] = EchoKey });
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        using var infrastructureResponse = await admin.PostAsync($"/api/admin/plugins/{SettingsId}/unload", null);
        using var lockedResponse = await admin.PostAsync($"/api/admin/plugins/{EchoId}/load", null);
        using var unknownResponse = await admin.PostAsync($"/api/admin/plugins/{Guid.NewGuid()}/load", null);
        var plugins = await GetPluginsAsync(admin);

        Assert.Equal(HttpStatusCode.Conflict, infrastructureResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, lockedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        Assert.False(IsLoaded(filyTestServer, EchoKey));
        Assert.False(plugins[EchoId].GetProperty("loaded").GetBoolean());
        // Set on the command line here; an environment variable would show as Fily__Plugins__Disabled.
        Assert.Equal("--Fily:Plugins:Disabled", plugins[EchoId].GetProperty("lockedBy").GetString());
    }

    /// <summary>
    /// A feature plug-in that fails at start does not stop Fily while someone can still sign in: it shows
    /// as failed, and once unloaded it shows as unloaded, no longer failed.
    /// </summary>
    [Fact]
    public async Task StartsWithoutAFailedPluginAndForgetsTheFailureOnUnload()
    {
        // The OIDC plug-in fails without its settings; the test server's fake sign-in stays.
        var settings = new Dictionary<string, string> { ["Fily:Oidc:Authority"] = "", ["Fily:Oidc:ClientId"] = "" };
        await using var filyTestServer = new FilyTestServer(TestPlugins.CopyTo(Path.Combine(_workDirectory, "oidc"), TestPlugins.Oidc), settings, true, true);
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        const string OidcId = "5c1d8e2a-7f4b-4a93-8e60-2b9d4f1a7c35";

        var failed = await WaitForAsync(admin, p => p[OidcId].GetProperty("instances").GetArrayLength() == 1);
        Assert.Equal("Failed", failed[OidcId].GetProperty("instances")[0].GetProperty("state").GetString());
        Assert.Contains("ClientId", failed[OidcId].GetProperty("instances")[0].GetProperty("error").GetString(), StringComparison.Ordinal);

        using var unloadResponse = await admin.PostAsync($"/api/admin/plugins/{OidcId}/unload", null);
        Assert.Equal(HttpStatusCode.Accepted, unloadResponse.StatusCode);
        await WaitForAsync(admin, p => AllInstances(p[OidcId], "Unloaded", 1));
    }

    /// <summary>
    /// A sign-in plug-in already switched off counts as gone even before this pod has unloaded it, so a
    /// second unload right after cannot take the last sign-in plug-in with it.
    /// </summary>
    [Fact]
    public async Task KeepsTheLastSignInPluginWhileAnotherIsStillBeingUnloaded()
    {
        await using var fakeOidcServer = await Fakes.FakeOidcServer.StartAsync();
        var settings = new Dictionary<string, string>
        {
            ["Fily:Oidc:Authority"] = fakeOidcServer.Authority,
            ["Fily:Oidc:ClientId"] = "fily",
            ["Fily:Oidc:ClientSecret"] = "secret",
            ["Fily:Oidc:RequireHttpsMetadata"] = "false",
        };
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "two-sign-ins"), TestPlugins.Oidc, TestPlugins.SignInProbe);
        await using var filyTestServer = new FilyTestServer(pluginDirectory, settings, true, true) { FakeSignIn = false };
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        const string OidcId = "5c1d8e2a-7f4b-4a93-8e60-2b9d4f1a7c35";
        const string ProbeId = "9b2f4c71-6e38-4d05-a1c9-3f7e8d2b5a64";

        // Switched off without the event, so this pod keeps it loaded until its next heartbeat.
        await filyTestServer.PluginStateStore.SetDesiredStateAsync(Guid.Parse(OidcId), false, false, "root", CancellationToken.None);
        using var unloadResponse = await admin.PostAsync($"/api/admin/plugins/{ProbeId}/unload", null);

        Assert.True(IsLoaded(filyTestServer, "EByte.Fily.SignIn.Oidc"));
        Assert.Equal(HttpStatusCode.Conflict, unloadResponse.StatusCode);
    }

    /// <summary>The only sign-in plug-in cannot be unloaded, or nobody could sign in any more.</summary>
    [Fact]
    public async Task KeepsTheLastSignInPlugin()
    {
        await using var fakeOidcServer = await Fakes.FakeOidcServer.StartAsync();
        var settings = new Dictionary<string, string>
        {
            ["Fily:Oidc:Authority"] = fakeOidcServer.Authority,
            ["Fily:Oidc:ClientId"] = "fily",
            ["Fily:Oidc:ClientSecret"] = "secret",
            ["Fily:Oidc:RequireHttpsMetadata"] = "false",
        };
        await using var filyTestServer = new FilyTestServer(TestPlugins.CopyTo(Path.Combine(_workDirectory, "oidc"), TestPlugins.Oidc), settings, true, true) { FakeSignIn = false };
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        const string OidcId = "5c1d8e2a-7f4b-4a93-8e60-2b9d4f1a7c35";

        using var unloadResponse = await admin.PostAsync($"/api/admin/plugins/{OidcId}/unload", null);
        var plugins = await GetPluginsAsync(admin);

        Assert.Equal(HttpStatusCode.Conflict, unloadResponse.StatusCode);
        Assert.Contains("only plug-in for Sign-in", plugins[OidcId].GetProperty("unloadBlockedReason").GetString(), StringComparison.Ordinal);
        Assert.True(IsLoaded(filyTestServer, "EByte.Fily.SignIn.Oidc"));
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

    private static bool AllInstances(JsonElement plugin, string state, int count)
    {
        var instances = plugin.GetProperty("instances").EnumerateArray().ToList();
        return instances.Count == count && instances.All(i => i.GetProperty("state").GetString() == state);
    }

    private static bool OnInstances(JsonElement plugin, string state, params string[] instanceNames)
    {
        var instances = plugin.GetProperty("instances").EnumerateArray().ToList();
        return instanceNames.All(n => instances.Any(i => i.GetProperty("instance").GetString() == n && i.GetProperty("state").GetString() == state));
    }

    private static async Task<Dictionary<string, JsonElement>> GetPluginsAsync(HttpClient admin)
    {
        var plugins = await admin.GetFromJsonAsync<JsonElement[]>("/api/admin/plugins");
        return plugins!.ToDictionary(p => p.GetProperty("id").GetString()!);
    }

    private static async Task<Dictionary<string, JsonElement>> WaitForAsync(HttpClient admin, Func<Dictionary<string, JsonElement>, bool> condition)
    {
        var deadline = DateTime.UtcNow + _timeout;
        while (true)
        {
            var plugins = await GetPluginsAsync(admin);
            if (condition(plugins))
            {
                return plugins;
            }

            Assert.True(DateTime.UtcNow < deadline, "The plug-ins did not reach the expected state: " + JsonSerializer.Serialize(plugins));
            await Task.Delay(100);
        }
    }

    private FilyTestServer PostgreSqlPod()
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, Guid.NewGuid().ToString("N")), TestPlugins.PostgreSql, TestPlugins.EventEcho);
        var settings = new Dictionary<string, string>
        {
            ["Fily:PostgreSql:ConnectionString"] = PostgreSqlFactAttribute.ConnectionString ?? string.Empty,
            ["Fily:InstanceName"] = "pod-" + Guid.NewGuid().ToString("N")[..6],
        };
        var filyTestServer = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: true);
        filyTestServer.CreateClient().Dispose();
        return filyTestServer;
    }

    private FilyTestServer Pod(FilyTestServer? sharedWith = null, IReadOnlyDictionary<string, string>? extraSettings = null, params string[] extraPlugins)
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, Guid.NewGuid().ToString("N")), [TestPlugins.Settings, TestPlugins.EventEcho, .. extraPlugins]);
        var settings = new Dictionary<string, string>(extraSettings ?? new Dictionary<string, string>()) { ["Fily:InstanceName"] = "pod-" + Guid.NewGuid().ToString("N")[..6] };
        var filyTestServer = new FilyTestServer(pluginDirectory, new Dictionary<string, string>(), fakeMetadataAndLeases: true, fakeBlobs: true)
        {
            ExtraSettings = settings,
            PluginDataProvider = sharedWith?.PluginDataProvider ?? new(),
            EventBus = sharedWith?.EventBus ?? new(),
            XmlRepository = sharedWith?.XmlRepository ?? new(),
            PluginStateStore = sharedWith?.PluginStateStore ?? new(),
        };
        // Starts the pod, so it loads its plug-ins and reports before the test goes on.
        filyTestServer.CreateClient().Dispose();
        return filyTestServer;
    }
}
