using Amazon.S3.Model;
using EByte.Fily.Contracts;
using EByte.Fily.Contracts.Storage;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>The S3 blob store plug-in against a real S3-compatible server.</summary>
public sealed class S3BlobStoreTests : IDisposable
{
    private const int MiB = 1024 * 1024;

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>
    /// tus requests of any size, smaller and larger than a part, become one blob: full parts go to
    /// S3 as they fill, the rest waits in a tail object for the next request.
    /// </summary>
    [S3Fact]
    public async Task UploadsInRequestsThatDoNotMatchTheParts()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(), S3FactAttribute.Settings(5), fakeMetadataAndLeases: true, fakeBlobs: false);
        using var httpClient = filyTestServer.CreateClient();
        var content = TusTestClient.RandomBytes((12 * MiB) + 12345);

        var location = await TusTestClient.CreateUploadAsync(httpClient, "video.mp4", content.Length);
        await TusTestClient.PatchAsync(httpClient, location, 0, content[..MiB]);
        await TusTestClient.PatchAsync(httpClient, location, MiB, content[MiB..(7 * MiB)]);
        Assert.Equal(7 * MiB, await TusTestClient.HeadOffsetAsync(httpClient, location));
        await TusTestClient.PatchAsync(httpClient, location, 7 * MiB, content[(7 * MiB)..]);

        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal(content, await httpClient.GetByteArrayAsync($"/api/files/{file.Id}/content"));
    }

    /// <summary>
    /// The bytes read before a request broke off stay stored, and a second pod, which shares nothing
    /// with the first but the bucket, finishes the upload. Completing twice changes nothing.
    /// </summary>
    [S3Fact]
    public async Task KeepsTheBytesOfABrokenRequestForAnotherPod()
    {
        var settings = S3FactAttribute.Settings(5);
        var pluginDirectory = PluginDirectory();
        using var firstPod = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: true, fakeBlobs: false);
        using var secondPod = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: true, fakeBlobs: false);
        var firstStore = BlobStore(firstPod);
        var secondStore = BlobStore(secondPod);
        var content = TusTestClient.RandomBytes((6 * MiB) + 100);

        var uploadId = await firstStore.StartUploadAsync(CancellationToken.None);
        await Assert.ThrowsAsync<IOException>(() => firstStore.AppendAsync(uploadId, new FailingStream(content[..(5 * MiB + 10)]), content.Length, CancellationToken.None));
        Assert.Equal((5 * MiB) + 10, await secondStore.GetUploadedLengthAsync(uploadId, CancellationToken.None));
        await Assert.ThrowsAsync<IOException>(() => secondStore.AppendAsync(uploadId, new FailingStream(content[(5 * MiB + 10)..(5 * MiB + 20)]), content.Length, CancellationToken.None));
        Assert.Equal((5 * MiB) + 20, await firstStore.GetUploadedLengthAsync(uploadId, CancellationToken.None));
        var appended = await firstStore.AppendAsync(uploadId, new MemoryStream(content[(5 * MiB + 20)..]), content.Length - (5 * MiB) - 20, CancellationToken.None);

        Assert.Equal(content.Length - (5 * MiB) - 20, appended);
        var blobId = await secondStore.CompleteUploadAsync(uploadId, CancellationToken.None);
        Assert.Equal(blobId, await firstStore.CompleteUploadAsync(uploadId, CancellationToken.None));
        Assert.Equal(content.Length, await firstStore.GetUploadedLengthAsync(uploadId, CancellationToken.None));
        await using var blobStream = await firstStore.OpenReadAsync(blobId, CancellationToken.None);
        using var memoryStream = new MemoryStream();
        await blobStream.CopyToAsync(memoryStream);
        Assert.Equal(content, memoryStream.ToArray());
    }

    /// <summary>
    /// A pod that died after it wrote a part but before it deleted the tail that went into the part
    /// leaves that tail behind. It must not count: neither in the offset nor in the blob.
    /// </summary>
    [S3Fact]
    public async Task IgnoresTheTailOfAPartThatWasWritten()
    {
        var settings = S3FactAttribute.Settings(5);
        using var filyTestServer = new FilyTestServer(PluginDirectory(), settings, fakeMetadataAndLeases: true, fakeBlobs: false);
        var blobStore = BlobStore(filyTestServer);
        var content = TusTestClient.RandomBytes((5 * MiB) + 100);

        var uploadId = await blobStore.StartUploadAsync(CancellationToken.None);
        await blobStore.AppendAsync(uploadId, new MemoryStream(content[..((5 * MiB) + 10)]), content.Length, CancellationToken.None);
        using (var amazonS3Client = S3FactAttribute.CreateClient(settings))
        {
            await amazonS3Client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = settings["Fily:S3Blobs:Bucket"],
                Key = $"{settings["Fily:S3Blobs:KeyPrefix"]}uploads/{uploadId[..32]}/tail-1",
                ContentBody = "left behind",
            });
        }

        Assert.Equal((5 * MiB) + 10, await blobStore.GetUploadedLengthAsync(uploadId, CancellationToken.None));
        await blobStore.AppendAsync(uploadId, new MemoryStream(content[((5 * MiB) + 10)..]), content.Length - (5 * MiB) - 10, CancellationToken.None);
        var blobId = await blobStore.CompleteUploadAsync(uploadId, CancellationToken.None);
        await using var blobStream = await blobStore.OpenReadAsync(blobId, CancellationToken.None);
        using var memoryStream = new MemoryStream();
        await blobStream.CopyToAsync(memoryStream);
        Assert.Equal(content, memoryStream.ToArray());
    }

    /// <summary>An empty upload becomes an empty blob, an aborted one is gone, and an unknown blob is not found.</summary>
    [S3Fact]
    public async Task HandlesEmptyAbortedAndMissingBlobs()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(), S3FactAttribute.Settings(5), fakeMetadataAndLeases: true, fakeBlobs: false);
        var blobStore = BlobStore(filyTestServer);

        var emptyUploadId = await blobStore.StartUploadAsync(CancellationToken.None);
        var emptyBlobId = await blobStore.CompleteUploadAsync(emptyUploadId, CancellationToken.None);
        await using (var blobStream = await blobStore.OpenReadAsync(emptyBlobId, CancellationToken.None))
        {
            Assert.Equal(-1, blobStream.ReadByte());
        }

        var abortedUploadId = await blobStore.StartUploadAsync(CancellationToken.None);
        await blobStore.AppendAsync(abortedUploadId, new MemoryStream([1, 2, 3]), 3, CancellationToken.None);
        await blobStore.AbortUploadAsync(abortedUploadId, CancellationToken.None);
        await blobStore.AbortUploadAsync(abortedUploadId, CancellationToken.None);
        await Assert.ThrowsAsync<FileNotFoundException>(() => blobStore.GetUploadedLengthAsync(abortedUploadId, CancellationToken.None));
        await Assert.ThrowsAsync<FileNotFoundException>(() => blobStore.OpenReadAsync(Guid.NewGuid().ToString("N"), CancellationToken.None));
    }

    /// <summary>A request with more bytes than announced keeps the bytes up to the limit.</summary>
    [S3Fact]
    public async Task StopsAtTheAnnouncedLength()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(), S3FactAttribute.Settings(5), fakeMetadataAndLeases: true, fakeBlobs: false);
        var blobStore = BlobStore(filyTestServer);

        var uploadId = await blobStore.StartUploadAsync(CancellationToken.None);
        await Assert.ThrowsAsync<InvalidDataException>(() => blobStore.AppendAsync(uploadId, new MemoryStream(new byte[100]), 60, CancellationToken.None));

        Assert.Equal(60, await blobStore.GetUploadedLengthAsync(uploadId, CancellationToken.None));
        await blobStore.AbortUploadAsync(uploadId, CancellationToken.None);
    }

    /// <summary>The S3 plug-in (AWS SDK) can be unloaded completely after it served requests.</summary>
    [S3Fact]
    public async Task UnloadsTheS3PluginAfterUse()
    {
        await using var filyTestServer = new FilyTestServer(PluginDirectory(), S3FactAttribute.Settings(5), fakeMetadataAndLeases: true, fakeBlobs: false);
        using var httpClient = filyTestServer.CreateClient();
        var location = await TusTestClient.CreateUploadAsync(httpClient, "a.txt", 3);
        await TusTestClient.PatchAsync(httpClient, location, 0, "abc"u8.ToArray());
        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal("abc"u8.ToArray(), await httpClient.GetByteArrayAsync($"/api/files/{file.Id}/content"));

        // Leave the stack frames of the last request, which the test server ran on this thread.
        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("Fily.S3Blobs");

        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static IBlobStore BlobStore(FilyTestServer filyTestServer)
    {
        return filyTestServer.Services.GetRequiredService<IFilyStores>().Blobs;
    }

    private string PluginDirectory()
    {
        // Both blob stores, as in the image: Fily:BlobStore picks the S3 one.
        return TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), TestPlugins.Files, TestPlugins.FileSystemBlobs, TestPlugins.S3Blobs);
    }
}
