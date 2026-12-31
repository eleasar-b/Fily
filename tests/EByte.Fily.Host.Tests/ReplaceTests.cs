using System.Net;
using System.Net.Http.Json;
using EByte.Fily.Host.Storage;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of replacing a file's content by uploading.</summary>
public sealed class ReplaceTests
{
    /// <summary>
    /// The file keeps its id, name and share link and gets the new content; the old blob is deleted by the
    /// cleanup once its grace time has passed.
    /// </summary>
    [Fact]
    public async Task ReplacesTheContentAndDropsTheOldBlob()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var httpClient = filyTestServer.CreateClient();
        using var visitor = filyTestServer.CreateClient();
        visitor.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "1");
        var file = await FileOperationTests.UploadAsync(httpClient, null, "a.txt", "abc"u8.ToArray());
        var oldBlobId = (await filyTestServer.MetadataStore.GetNodeAsync(file.Id, CancellationToken.None))!.BlobId!;
        using var linkResponse = await httpClient.PutAsJsonAsync($"/api/ebyte.fily.files/{file.Id}/link", new { passwordRequired = false });
        var link = (await linkResponse.Content.ReadFromJsonAsync<ShareLinkResponse>())!;

        await ReplaceAsync(httpClient, file.Id, "hello"u8.ToArray());
        manualTimeProvider.Advance(TimeSpan.FromHours(2));
        var (_, blobCount) = await filyTestServer.Services.GetRequiredService<StorageCleanup>().RunOnceAsync(CancellationToken.None);

        var replaced = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal((file.Id, "a.txt", 5L), (replaced.Id, replaced.Name, replaced.Size));
        Assert.Equal("hello"u8.ToArray(), await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
        Assert.Equal("hello"u8.ToArray(), await visitor.GetByteArrayAsync($"{link.Api}/files/{file.Id}/content"));
        Assert.Equal(1, blobCount);
        Assert.False(filyTestServer.BlobStore.Contains(oldBlobId));
    }

    /// <summary>Only the growth needs room in the quota.</summary>
    [Fact]
    public async Task CountsOnlyTheGrowthAgainstTheQuota()
    {
        using var filyTestServer = new FilyTestServer { DefaultQuotaBytes = 5 };
        using var httpClient = filyTestServer.CreateClient();
        var file = await FileOperationTests.UploadAsync(httpClient, null, "a.txt", "abcd"u8.ToArray());

        await ReplaceAsync(httpClient, file.Id, "abcde"u8.ToArray());
        using var tooLarge = await httpClient.SendAsync(TusTestClient.CreateUploadRequest("a.txt", 6, null, file.Id));

        await ProblemTests.AssertProblemAsync(tooLarge, 507, "fily.quota-exceeded");
    }

    /// <summary>Replacing needs write access to the file, and a file: read access or a folder id is refused.</summary>
    [Fact]
    public async Task ReplacingNeedsWriteAccessToAFile()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var bobId = (await AccessTests.GetUserIdAsync(bob)).ToString();
        var folder = await TusTestClient.CreateFolderInRootAsync(ada, "Shared");
        var file = await FileOperationTests.UploadAsync(ada, folder.Id, "a.txt", "abc"u8.ToArray());
        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId, "Read");

        using var readOnly = await bob.SendAsync(TusTestClient.CreateUploadRequest("a.txt", 1, null, file.Id));
        using var aFolder = await ada.SendAsync(TusTestClient.CreateUploadRequest("a.txt", 1, null, folder.Id));
        await AccessTests.SetAccessAsync(ada, folder.Id, "User", bobId, "Write");
        await ReplaceAsync(bob, file.Id, "b"u8.ToArray());

        await ProblemTests.AssertProblemAsync(readOnly, 403, "files.access-needed");
        await ProblemTests.AssertProblemAsync(aFolder, 404, "fily.not-found");
        Assert.Equal("b"u8.ToArray(), await ada.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
    }

    /// <summary>An upload whose file is removed for good before it finishes is discarded with its blob.</summary>
    [Fact]
    public async Task DiscardsAReplacementWhoseFileIsGone()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var file = await FileOperationTests.UploadAsync(httpClient, null, "a.txt", "abc"u8.ToArray());
        using var created = await httpClient.SendAsync(TusTestClient.CreateUploadRequest("a.txt", 2, null, file.Id));
        var location = created.Headers.Location!.OriginalString;
        await FileOperationTests.DeleteAsync(httpClient, file.Id);
        using (var emptied = await httpClient.DeleteAsync("/api/ebyte.fily.files/trash"))
        {
            Assert.Equal(HttpStatusCode.NoContent, emptied.StatusCode);
        }

        using var finished = await TusTestClient.SendPatchAsync(httpClient, location, 0, "xy"u8.ToArray());

        Assert.Equal(HttpStatusCode.NoContent, finished.StatusCode);
        Assert.Empty(await TusTestClient.GetRootChildrenAsync(httpClient));
        // Only the removed file's own blob is left, waiting for the cleanup.
        Assert.Equal(1, filyTestServer.BlobStore.BlobCount);
    }

    internal static async Task ReplaceAsync(HttpClient httpClient, Guid fileId, byte[] content)
    {
        using var httpRequestMessage = TusTestClient.CreateUploadRequest("ignored.txt", content.Length, null, fileId);
        using var httpResponseMessage = await httpClient.SendAsync(httpRequestMessage);
        Assert.Equal(HttpStatusCode.Created, httpResponseMessage.StatusCode);
        await TusTestClient.PatchAsync(httpClient, httpResponseMessage.Headers.Location!.OriginalString, 0, content);
    }
}
