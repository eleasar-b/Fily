using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Data.Provider;
using EByte.Fily.Contracts.Settings;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// The settings page's API: values and where they come from, locks set by the deployment, saving
/// for every pod, secrets, validation, and reloading a plug-in when a start setting changes.
/// </summary>
public sealed class SettingsTests : IDisposable
{
    private const string Section = "Fily:SettingsProbe";
    private const string LockedVariable = "Fily__SettingsProbe__Locked";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    // The settings plug-in keeps every saved value in one item of this collection.
    private static readonly DataCollectionSchema _settingsCollection = new("EByte.Fily.Settings", "settings", []);

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>A value set by an environment variable is locked and names the variable; a bootstrap value is shown, a secret is not.</summary>
    [Fact]
    public async Task ShowsWhereEachValueComesFrom()
    {
        Environment.SetEnvironmentVariable(LockedVariable, "from-env");
        try
        {
            await using var filyTestServer = Pod();
            using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
            using var probe = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
            await SaveAsync(admin, new() { ["Fily:SettingsProbe:ApiKey"] = "s3cret" });

            var fields = await GetFieldsAsync(admin);

            Assert.Equal("Deployment", fields["Locked"].GetProperty("source").GetString());
            Assert.Equal(LockedVariable, fields["Locked"].GetProperty("lockedBy").GetString());
            Assert.Equal("from-env", fields["Locked"].GetProperty("value").GetString());
            Assert.True(fields["Endpoint"].GetProperty("isBootstrap").GetBoolean());
            Assert.Equal("https://probe.example", fields["Endpoint"].GetProperty("value").GetString());
            Assert.Equal("Fily__SettingsProbe__Endpoint", fields["Endpoint"].GetProperty("environmentVariable").GetString());
            Assert.Equal("Default", fields["Greeting"].GetProperty("source").GetString());
            Assert.Equal("Hello", fields["Greeting"].GetProperty("value").GetString());
            Assert.Equal(JsonValueKind.Null, fields["ApiKey"].GetProperty("value").ValueKind);
            Assert.True(fields["ApiKey"].GetProperty("isSet").GetBoolean());
            Assert.Equal("Fily:SettingsProbe:UseApiKey", fields["ApiKey"].GetProperty("visibleWhen").GetProperty("key").GetString());
            Assert.Equal("true", fields["ApiKey"].GetProperty("visibleWhen").GetProperty("value").GetString());
            Assert.Equal(JsonValueKind.Null, fields["Greeting"].GetProperty("visibleWhen").ValueKind);
            Assert.Equal("from-env", (await GetProbeAsync(probe)).GetProperty("locked").GetString());
        }
        finally
        {
            Environment.SetEnvironmentVariable(LockedVariable, null);
        }
    }

    /// <summary>A value saved on one pod reaches the other; a secret is stored encrypted; a reset brings the default back.</summary>
    [Fact]
    public async Task SavesValuesForEveryPod()
    {
        await using var firstPod = Pod();
        await using var secondPod = Pod(firstPod);
        using var admin = TestUsers.CreateClient(firstPod, "root", TestUsers.AdminGroup);
        using var secondProbe = secondPod.CreateClient();

        await SaveAsync(admin, new() { ["Fily:SettingsProbe:Greeting"] = "Howdy", ["Fily:SettingsProbe:ApiKey"] = "s3cret", ["Fily:SettingsProbe:Limit"] = "7" });

        var probeValues = await GetProbeAsync(secondProbe);
        Assert.Equal("Howdy", probeValues.GetProperty("greeting").GetString());
        Assert.Equal("s3cret", probeValues.GetProperty("apiKey").GetString());
        Assert.Equal(7, probeValues.GetProperty("limit").GetInt32());
        var storedApiKey = Assert.Single(await LoadStoredAsync(firstPod), s => s.GetProperty("key").GetString() == "Fily:SettingsProbe:ApiKey");
        Assert.True(storedApiKey.GetProperty("isSecret").GetBoolean());
        Assert.DoesNotContain("s3cret", storedApiKey.GetProperty("value").GetString(), StringComparison.Ordinal);

        await SaveAsync(admin, new() { ["Fily:SettingsProbe:Greeting"] = null, ["Fily:SettingsProbe:ApiKey"] = "" });

        Assert.Equal("s3cret", (await GetProbeAsync(secondProbe)).GetProperty("apiKey").GetString());

        Assert.Equal("Hello", (await GetProbeAsync(secondProbe)).GetProperty("greeting").GetString());
        Assert.Equal("Default", (await GetFieldsAsync(admin))["Greeting"].GetProperty("source").GetString());
    }

    /// <summary>After its event bus connection comes back, a pod applies a change it missed while it was away.</summary>
    [Fact]
    public async Task CatchesUpAfterTheEventBusReconnects()
    {
        await using var filyTestServer = Pod();
        using var probe = filyTestServer.CreateClient();
        Assert.Equal("Hello", (await GetProbeAsync(probe)).GetProperty("greeting").GetString());

        // Saved by another pod whose event never arrived.
        await filyTestServer.PluginDataProvider.WriteAsync(
            [new DataWrite(_settingsCollection, "current", """{"values":[{"key":"Fily:SettingsProbe:Greeting","value":"Missed","isSecret":false,"updatedBy":"root","updatedAt":"2026-12-17T09:00:00+00:00"}]}""", null)],
            CancellationToken.None);
        await filyTestServer.EventBus.RaiseConnectedAsync();

        Assert.Equal("Missed", (await GetProbeAsync(probe)).GetProperty("greeting").GetString());
    }

    /// <summary>Invalid values, bootstrap and locked settings, and unknown keys are refused, and nothing of the request is saved; hidden settings are not checked.</summary>
    [Fact]
    public async Task RefusesWhatCannotBeSaved()
    {
        await using var filyTestServer = Pod(extraSettings: new Dictionary<string, string> { ["Fily:SettingsProbe:Locked"] = "deployed" });
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        await AssertRefusedAsync(admin, new() { ["Fily:SettingsProbe:Greeting"] = "Howdy", ["Fily:SettingsProbe:Limit"] = "11" }, "The field Upper limit must be between 1 and 10.");
        await AssertRefusedAsync(admin, new() { ["Fily:SettingsProbe:Limit"] = "many" }, "Upper limit must be a whole number.");
        await AssertRefusedAsync(admin, new() { ["Fily:SettingsProbe:Endpoint"] = "https://other.example" }, "Fily__SettingsProbe__Endpoint");
        await AssertRefusedAsync(admin, new() { ["Fily:SettingsProbe:Locked"] = "ui" }, "is set by");
        await AssertRefusedAsync(admin, new() { ["Fily:SettingsProbe:Unknown"] = "x" }, "not a setting");

        await AssertRefusedAsync(admin, new() { ["Fily:SettingsProbe:UseApiKey"] = "true" }, "API key");
        await AssertRefusedAsync(admin, new() { ["Fily:SettingsProbe:Limit"] = "8", ["Fily:SettingsProbe:MaxLimit"] = "6" }, "must not be larger than the largest limit");

        // Each problem names the settings it is about, so the page shows it under those fields.
        using (var response = await admin.PutAsJsonAsync("/api/ebyte.fily.settings/" + Section, new { values = new Dictionary<string, string?> { ["Fily:SettingsProbe:Limit"] = "8", ["Fily:SettingsProbe:MaxLimit"] = "6" } }))
        {
            var fieldProblems = (await ProblemTests.AssertProblemAsync(response, 400, "fily.invalid-input")).GetProperty("errors").EnumerateArray();
            Assert.Equal(["Fily:SettingsProbe:Limit", "Fily:SettingsProbe:MaxLimit"], fieldProblems.Select(p => p.GetProperty("field").GetString()));
        }

        Assert.Empty(await LoadStoredAsync(filyTestServer));
        // The required API key is hidden while it is not used, so it does not block other values.
        await SaveAsync(admin, new() { ["Fily:SettingsProbe:Greeting"] = "Howdy" });
        using var notFound = await admin.PutAsJsonAsync("/api/ebyte.fily.settings/Fily:Nothing", new { values = new Dictionary<string, string?> { ["Fily:Nothing:A"] = "x" } });
        await ProblemTests.AssertProblemAsync(notFound, 404, "fily.not-found");
    }

    /// <summary>Only administrators see and change settings.</summary>
    [Fact]
    public async Task IsForAdministratorsOnly()
    {
        await using var filyTestServer = Pod();
        using var user = TestUsers.CreateClient(filyTestServer, "someone");

        using var getResponse = await user.GetAsync("/api/ebyte.fily.settings");
        using var putResponse = await user.PutAsJsonAsync("/api/ebyte.fily.settings/" + Section, new { values = new Dictionary<string, string?> { ["Fily:SettingsProbe:Greeting"] = "x" } });

        Assert.Equal(HttpStatusCode.Forbidden, getResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, putResponse.StatusCode);
        Assert.Empty(await LoadStoredAsync(filyTestServer));
    }

    /// <summary>A changed start setting reloads the feature plug-in, which then reads the new value when it starts.</summary>
    [Fact]
    public async Task ReloadsAPluginWhenAStartSettingChanges()
    {
        await using var filyTestServer = Pod();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        Assert.Equal("Hi", (await GetProbeAsync(admin)).GetProperty("startGreeting").GetString());

        await SaveAsync(admin, new() { ["Fily:SettingsProbe:StartGreeting"] = "Yo" });

        var deadline = DateTime.UtcNow + _timeout;
        string? startGreeting;
        do
        {
            await Task.Delay(50);
            using var response = await admin.GetAsync("/api/ebyte.fily.tests.settingsprobe");
            startGreeting = response.IsSuccessStatusCode ? (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("startGreeting").GetString() : null;
        }
        while (startGreeting != "Yo" && DateTime.UtcNow < deadline);

        Assert.Equal("Yo", startGreeting);
    }

    /// <summary>The host keeps nothing of an unloaded plug-in whose settings it read and validated, and stops showing them.</summary>
    [Fact]
    public async Task ForgetsTheSettingsOfAnUnloadedPlugin()
    {
        await using var filyTestServer = Pod();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);
        await SaveAsync(admin, new() { ["Fily:SettingsProbe:Greeting"] = "Howdy" });
        using (var probeResponse = await admin.GetAsync("/api/ebyte.fily.tests.settingsprobe"))
        {
            Assert.Equal(HttpStatusCode.OK, probeResponse.StatusCode);
        }

        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("EByte.Fily.Tests.SettingsProbe");

        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
        var sections = await admin.GetFromJsonAsync<JsonElement>("/api/ebyte.fily.settings");
        Assert.DoesNotContain(sections.EnumerateArray(), s => s.GetProperty("section").GetString() == Section);
    }

    /// <summary>A real plug-in's settings show up read-only, and the settings page is one of the shell's apps.</summary>
    [Fact]
    public async Task ShowsTheSettingsOfThePluginsAndServesThePage()
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "real"), TestPlugins.Settings, TestPlugins.FileSystemBlobs);
        await using var filyTestServer = new FilyTestServer(pluginDirectory, new Dictionary<string, string>(), fakeMetadataAndLeases: true, fakeBlobs: true)
        {
            ExtraSettings = new Dictionary<string, string> { ["Fily:FileSystemBlobs:RootPath"] = Path.Combine(_workDirectory, "blobs") },
        };
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var sections = await admin.GetFromJsonAsync<JsonElement>("/api/ebyte.fily.settings");
        var section = sections.EnumerateArray().Single(s => s.GetProperty("section").GetString() == "Fily:FileSystemBlobs");
        var rootPath = Assert.Single(section.GetProperty("settings").EnumerateArray());
        Assert.Equal("Infrastructure", section.GetProperty("stage").GetString());
        Assert.True(rootPath.GetProperty("isBootstrap").GetBoolean());
        Assert.Equal("Fily__FileSystemBlobs__RootPath", rootPath.GetProperty("environmentVariable").GetString());

        var apps = await admin.GetFromJsonAsync<JsonElement>("/api/shell/apps");
        var entry = apps.EnumerateArray().Single(a => a.GetProperty("key").GetString() == "EByte.Fily.Settings").GetProperty("entry").GetString();
        using var script = await admin.GetAsync(entry);
        Assert.Equal(HttpStatusCode.OK, script.StatusCode);
        Assert.Contains("fily-settings", await script.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    /// <summary>Fily's own section: the default quota applies at once, the admin group only comes from the deployment.</summary>
    [Fact]
    public async Task ChangesTheDefaultQuotaOnThePage()
    {
        await using var filyTestServer = Pod();
        using var admin = TestUsers.CreateClient(filyTestServer, "root", TestUsers.AdminGroup);

        var sections = await admin.GetFromJsonAsync<JsonElement>("/api/ebyte.fily.settings");
        using var saved = await admin.PutAsJsonAsync("/api/ebyte.fily.settings/Fily:Users", new { values = new Dictionary<string, string?> { ["Fily:Users:DefaultQuota"] = "2.5Gi" } });
        var summary = await admin.GetFromJsonAsync<AdminUserSummaryResponse>("/api/admin/users/summary");
        using var negative = await admin.PutAsJsonAsync("/api/ebyte.fily.settings/Fily:Users", new { values = new Dictionary<string, string?> { ["Fily:Users:DefaultQuota"] = "50 GB" } });
        using var adminGroup = await admin.PutAsJsonAsync("/api/ebyte.fily.settings/Fily:Users", new { values = new Dictionary<string, string?> { ["Fily:Users:AdminGroup"] = "everyone" } });

        var users = sections.EnumerateArray().First();
        Assert.Equal(("Fily", "Fily:Users"), (users.GetProperty("pluginKey").GetString(), users.GetProperty("section").GetString()));
        Assert.True(users.GetProperty("settings").EnumerateArray().Single(f => f.GetProperty("key").GetString() == "Fily:Users:AdminGroup").GetProperty("isBootstrap").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.Equal(5L << 29, summary!.DefaultQuotaBytes);
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (negative.StatusCode, adminGroup.StatusCode));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static async Task SaveAsync(HttpClient admin, Dictionary<string, string?> values)
    {
        using var response = await admin.PutAsJsonAsync("/api/ebyte.fily.settings/" + Section, new { values });
        Assert.True(response.StatusCode == HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task AssertRefusedAsync(HttpClient admin, Dictionary<string, string?> values, string message)
    {
        using var response = await admin.PutAsJsonAsync("/api/ebyte.fily.settings/" + Section, new { values });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static async Task<Dictionary<string, JsonElement>> GetFieldsAsync(HttpClient admin)
    {
        var sections = await admin.GetFromJsonAsync<JsonElement>("/api/ebyte.fily.settings");
        var section = sections.EnumerateArray().Single(s => s.GetProperty("section").GetString() == Section);
        return section.GetProperty("settings").EnumerateArray().ToDictionary(f => f.GetProperty("key").GetString()!.Split(':')[^1]);
    }

    private static async Task<JsonElement[]> LoadStoredAsync(FilyTestServer filyTestServer)
    {
        var storedData = await filyTestServer.PluginDataProvider.GetAsync(_settingsCollection, "current", CancellationToken.None);
        return storedData is null ? [] : [.. JsonDocument.Parse(storedData.Json).RootElement.GetProperty("values").EnumerateArray()];
    }

    private static async Task<JsonElement> GetProbeAsync(HttpClient httpClient)
    {
        return await httpClient.GetFromJsonAsync<JsonElement>("/api/ebyte.fily.tests.settingsprobe");
    }

    private FilyTestServer Pod(FilyTestServer? sharedWith = null, IReadOnlyDictionary<string, string>? extraSettings = null)
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, Guid.NewGuid().ToString("N")), TestPlugins.Settings, TestPlugins.SettingsProbe);
        return new FilyTestServer(pluginDirectory, new Dictionary<string, string>(), fakeMetadataAndLeases: true, fakeBlobs: true)
        {
            ExtraSettings = extraSettings ?? new Dictionary<string, string> { ["Fily:SettingsProbe:Endpoint"] = "https://probe.example" },
            PluginDataProvider = sharedWith?.PluginDataProvider ?? new(),
            EventBus = sharedWith?.EventBus ?? new(),
            XmlRepository = sharedWith?.XmlRepository ?? new(),
        };
    }
}
