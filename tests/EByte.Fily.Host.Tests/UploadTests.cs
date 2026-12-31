using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of resumable uploads over the tus protocol.</summary>
public sealed class UploadTests
{
    /// <summary>An upload sent in two parts, with an offset check in between, becomes a file with the same content.</summary>
    [Fact]
    public async Task UploadsInPartsAndDownloads()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var content = TusTestClient.RandomBytes(100_000);

        var location = await TusTestClient.CreateUploadAsync(httpClient, "report.pdf", content.Length);
        Assert.Equal(40_000, await TusTestClient.PatchAsync(httpClient, location, 0, content[..40_000]));
        Assert.Equal(40_000, await TusTestClient.HeadOffsetAsync(httpClient, location));
        Assert.Equal(content.Length, await TusTestClient.PatchAsync(httpClient, location, 40_000, content[40_000..]));

        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal(("report.pdf", "File", content.Length), (file.Name, file.Kind, file.Size));
        Assert.Equal(content, await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
    }

    /// <summary>
    /// The completion fails after the last byte (as if the pod died or the database was gone). The
    /// next offset check of the client finishes the upload, and the file appears.
    /// </summary>
    [Fact]
    public async Task FinishesAnUploadWhoseCompletionFailed()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.txt", 3);
        filyTestServer.MetadataStore.FailNextCompletion = true;

        using (var httpResponseMessage = await TusTestClient.SendPatchAsync(httpClient, location, 0, "abc"u8.ToArray()))
        {
            Assert.False(httpResponseMessage.IsSuccessStatusCode);
        }

        Assert.Empty(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal(3, await TusTestClient.HeadOffsetAsync(httpClient, location));
        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal("abc"u8.ToArray(), await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
    }

    /// <summary>A second upload with a taken name gets a number instead of failing.</summary>
    [Fact]
    public async Task RenamesWhenTheNameIsTaken()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();

        for (var i = 0; i < 2; i++)
        {
            var location = await TusTestClient.CreateUploadAsync(httpClient, "a.txt", 3);
            await TusTestClient.PatchAsync(httpClient, location, 0, "abc"u8.ToArray());
        }

        var names = (await TusTestClient.GetRootChildrenAsync(httpClient)).Select(n => n.Name).Order();
        Assert.Equal(["a (2).txt", "a.txt"], names);
    }

    /// <summary>While another pod holds the upload's lease, a write is refused (423) and nothing is stored.</summary>
    [Fact]
    public async Task RefusesWritesWhileTheLeaseIsHeld()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.txt", 3);
        var lease = await filyTestServer.LeaseProvider.TryAcquireAsync("upload:" + location.Split('/')[^1], CancellationToken.None);

        using var httpResponseMessage = await TusTestClient.SendPatchAsync(httpClient, location, 0, "abc"u8.ToArray());

        Assert.NotNull(lease);
        Assert.Equal(HttpStatusCode.Locked, httpResponseMessage.StatusCode);
        await lease.DisposeAsync();
        Assert.Equal(0, await TusTestClient.HeadOffsetAsync(httpClient, location));
    }

    /// <summary>
    /// When the lease of an upload is lost while a write is in progress, the write stops with 409
    /// Conflict, and the client resumes from what was stored.
    /// </summary>
    [Fact]
    public async Task StopsAWriteWhenTheLeaseIsLost()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var content = TusTestClient.RandomBytes(100_000);
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.bin", content.Length);
        filyTestServer.BlobStore.AfterFirstPart = () => filyTestServer.LeaseProvider.Find("upload:" + location.Split('/')[^1])!.Lose();

        using var httpResponseMessage = await TusTestClient.SendPatchAsync(httpClient, location, 0, content);

        Assert.Equal(HttpStatusCode.Conflict, httpResponseMessage.StatusCode);
        var offset = await TusTestClient.HeadOffsetAsync(httpClient, location);
        Assert.InRange(offset, 1, content.Length - 1);
        await TusTestClient.PatchAsync(httpClient, location, offset, content[(int)offset..]);
        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal(content, await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
    }

    /// <summary>tusdotnet itself refuses more bytes than the upload announced, before the store sees them.</summary>
    [Fact]
    public async Task RefusesMoreBytesThanAnnounced()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.bin", 3);

        using var httpResponseMessage = await TusTestClient.SendPatchAsync(httpClient, location, 0, "abcdef"u8.ToArray());

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, httpResponseMessage.StatusCode);
    }

    /// <summary>An upload without a file name is refused.</summary>
    [Fact]
    public async Task RefusesUploadsWithoutAName()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        using var httpRequestMessage = TusTestClient.TusRequest(HttpMethod.Post, "/api/uploads");
        httpRequestMessage.Headers.Add("Upload-Length", "3");

        using var httpResponseMessage = await httpClient.SendAsync(httpRequestMessage);

        var fieldProblem = Assert.Single((await ProblemTests.AssertProblemAsync(httpResponseMessage, 400, "fily.invalid-input")).GetProperty("errors").EnumerateArray());
        Assert.Equal(("filename", "files.name-missing"), (fieldProblem.GetProperty("field").GetString(), fieldProblem.GetProperty("code").GetString()));
    }
}
