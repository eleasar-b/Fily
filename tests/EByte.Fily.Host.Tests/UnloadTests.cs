using System.Net;
using System.Net.Http.Json;
using EByte.Fily.Contracts.Sharing;
using EByte.Splicer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>The files plug-in can be unloaded completely after it served requests.</summary>
public sealed class UnloadTests
{
    /// <summary>
    /// After an upload, a listing and a visit to a share link, unloading the files plug-in frees it
    /// and its API is gone.
    /// </summary>
    [Fact]
    public async Task UnloadsTheFilesPluginAfterUse()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.txt", 3);
        await TusTestClient.PatchAsync(httpClient, location, 0, "abc"u8.ToArray());
        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));

        // The link goes straight into the store: a request with a JSON body keeps plug-ins in memory
        // (a Splicer issue of its own), and this test is about the share services.
        var passwordHash = new PasswordHasher<ShareLink>().HashPassword(null!, "pw");
        await filyTestServer.MetadataStore.SetShareLinkAsync(new ShareLink(file.Id, "unload-test", file.OwnerId, DateTimeOffset.UtcNow, null, passwordHash), CancellationToken.None);
        var share = await httpClient.GetFromJsonAsync<PublicShareDto>("/api/files/public/unload-test");
        Assert.True(share!.Locked);

        // The test server finishes a request on this thread, so this method can run on top of the
        // stack frames of the request that just ended; they would keep the plug-in alive.
        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("Files");

        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
        using var httpResponseMessage = await httpClient.GetAsync("/api/files/folders/root");
        Assert.Equal(HttpStatusCode.NotFound, httpResponseMessage.StatusCode);
    }
}
