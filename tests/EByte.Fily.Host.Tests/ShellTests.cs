using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the web UI shell the host serves.</summary>
public sealed class ShellTests
{
    /// <summary>The shell lists the files plug-in with the URL of its frontend, and that URL serves it.</summary>
    [Fact]
    public async Task ListsPluginFrontends()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();

        var apps = await httpClient.GetFromJsonAsync<List<ShellAppResponse>>("/api/shell/apps");
        using var httpResponseMessage = await httpClient.GetAsync("/apps/ebyte.fily.files/index.js");

        var app = Assert.Single(apps!);
        Assert.Equal("EByte.Fily.Files", app.Key);
        Assert.Equal("/apps/ebyte.fily.files/index.js", app.Entry);
        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
    }

    /// <summary>Client-side routes get the shell page, unknown API paths a 404.</summary>
    /// <param name="path">The requested path.</param>
    /// <param name="expectedStatusCode">The expected status code.</param>
    [Theory]
    [InlineData("/", HttpStatusCode.OK)]
    [InlineData("/files/123", HttpStatusCode.OK)]
    [InlineData("/api/unknown", HttpStatusCode.NotFound)]
    public async Task ServesTheShellForClientRoutes(string path, HttpStatusCode expectedStatusCode)
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();

        using var httpResponseMessage = await httpClient.GetAsync(path);

        Assert.Equal(expectedStatusCode, httpResponseMessage.StatusCode);
        if (expectedStatusCode == HttpStatusCode.OK)
        {
            Assert.Contains("/shell/shell.js", await httpResponseMessage.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    /// <summary>The shell's files are revalidated on every load, so a new release shows without a hard reload.</summary>
    [Theory]
    [InlineData("/shell/shell.js")]
    [InlineData("/admin/plugins")]
    public async Task TellsBrowsersToRevalidateTheShell(string path)
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();

        using var httpResponseMessage = await httpClient.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        Assert.True(httpResponseMessage.Headers.CacheControl?.NoCache);
    }
}
