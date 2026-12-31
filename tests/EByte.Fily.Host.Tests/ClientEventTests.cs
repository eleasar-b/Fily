using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using EByte.Fily.Contracts.Messaging;
using EByte.Fily.Host.Tests.Fakes;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Live updates: events that reach the browser tabs of an account through <c>GET /api/events</c>.</summary>
public sealed class ClientEventTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>An event raised on one pod reaches a tab connected to another, and only the account it is for.</summary>
    [Fact]
    public async Task ReachesTheAccountsTabsOnAnotherPod()
    {
        var eventBus = new InMemoryEventBus();
        await using var firstPod = new FilyTestServer { EventBus = eventBus };
        await using var secondPod = new FilyTestServer { EventBus = eventBus };
        using var adaClient = TestUsers.CreateClient(secondPod, "ada");
        using var graceClient = TestUsers.CreateClient(secondPod, "grace");
        var adaId = (await adaClient.GetFromJsonAsync<CurrentUserResponse>("/api/me"))!.Id;
        var graceId = (await graceClient.GetFromJsonAsync<CurrentUserResponse>("/api/me"))!.Id;
        using var adaResponse = await OpenAsync(adaClient);
        using var graceResponse = await OpenAsync(graceClient);
        await using var adaEvents = await ReadAsync(adaResponse);
        await using var graceEvents = await ReadAsync(graceResponse);
        Assert.Equal("connected", await NextAsync(adaEvents));
        Assert.Equal("connected", await NextAsync(graceEvents));

        var clientEvents = firstPod.Services.GetRequiredService<IClientEvents>();
        await clientEvents.RaiseAsync([adaId], "test.for-ada");
        // More ids than fit into one event of the bus; the last one must get it too.
        await clientEvents.RaiseAsync([adaId, .. Enumerable.Range(0, 250).Select(_ => Guid.NewGuid()), graceId], "test.for-both");

        Assert.Equal("test.for-ada", await NextAsync(adaEvents));
        Assert.Equal("test.for-both", await NextAsync(adaEvents));
        Assert.Equal("test.for-both", await NextAsync(graceEvents));
    }

    /// <summary>After the event bus was away, tabs are told to load again.</summary>
    [Fact]
    public async Task TellsTabsToLoadAgainWhenTheBusReconnects()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        using var httpResponseMessage = await OpenAsync(httpClient);
        await using var events = await ReadAsync(httpResponseMessage);
        Assert.Equal("connected", await NextAsync(events));

        await filyTestServer.EventBus.RaiseConnectedAsync();

        Assert.Equal("connected", await NextAsync(events));
    }

    /// <summary>
    /// Uploading, canceling an upload, copying and emptying the trash raise the storage event, and the files
    /// plug-in still unloads completely while the tab stays connected.
    /// </summary>
    [Fact]
    public async Task RaisesStorageChangesAndLetsThePluginUnload()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        using var httpResponseMessage = await OpenAsync(httpClient);
        await using var events = await ReadAsync(httpResponseMessage);
        Assert.Equal("connected", await NextAsync(events));

        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.txt", 3);
        await TusTestClient.PatchAsync(httpClient, location, 0, "abc"u8.ToArray());
        Assert.Equal(IClientEvents.StorageChanged, await NextAsync(events));

        var canceled = await TusTestClient.CreateUploadAsync(httpClient, "b.txt", 3);
        using (var deleteRequest = TusTestClient.TusRequest(HttpMethod.Delete, canceled))
        {
            using var deleteResponse = await httpClient.SendAsync(deleteRequest);
            deleteResponse.EnsureSuccessStatusCode();
        }

        Assert.Equal(IClientEvents.StorageChanged, await NextAsync(events));

        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        await FileOperationTests.CopyAsync(httpClient, file.Id, file.ParentId!.Value);
        Assert.Equal(IClientEvents.StorageChanged, await NextAsync(events));

        await FileOperationTests.DeleteAsync(httpClient, file.Id);
        using (var emptied = await httpClient.DeleteAsync("/api/ebyte.fily.files/trash"))
        {
            emptied.EnsureSuccessStatusCode();
        }

        Assert.Equal(IClientEvents.StorageChanged, await NextAsync(events));

        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("EByte.Fily.Files");

        Assert.True(unloadResult.WaitForCollection(_timeout), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
        await filyTestServer.EventBus.RaiseConnectedAsync();
        Assert.Equal("connected", await NextAsync(events));
    }

    /// <summary>Open streams end as soon as the host stops, so the shutdown does not wait for them.</summary>
    [Fact]
    public async Task EndsStreamsWhenTheHostStops()
    {
        await using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        using var httpResponseMessage = await OpenAsync(httpClient);
        await using var events = await ReadAsync(httpResponseMessage);
        Assert.Equal("connected", await NextAsync(events));

        filyTestServer.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        Assert.False(await events.MoveNextAsync().AsTask().WaitAsync(_timeout));
    }

    private static async Task<HttpResponseMessage> OpenAsync(HttpClient httpClient)
    {
        var httpResponseMessage = await httpClient.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead).WaitAsync(_timeout);
        Assert.Equal("text/event-stream", httpResponseMessage.Content.Headers.ContentType?.MediaType);
        return httpResponseMessage;
    }

    private static async Task<IAsyncEnumerator<SseItem<string>>> ReadAsync(HttpResponseMessage httpResponseMessage)
    {
        return SseParser.Create(await httpResponseMessage.Content.ReadAsStreamAsync()).EnumerateAsync().GetAsyncEnumerator();
    }

    private static async Task<string> NextAsync(IAsyncEnumerator<SseItem<string>> events)
    {
        do
        {
            Assert.True(await events.MoveNextAsync().AsTask().WaitAsync(_timeout), "The stream ended.");
        }
        while (events.Current.Data == "ping");

        return events.Current.Data;
    }
}
