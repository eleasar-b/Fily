using System.IO.Compression;
using System.Net;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Host.Tests.Fakes;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of downloading folders and files as one ZIP archive.</summary>
public sealed class ZipDownloadTests
{
    /// <summary>A selection holds folders with everything below them, empty folders included, but not the trash.</summary>
    [Fact]
    public async Task ZipsFoldersAndFiles()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        var docs = await TusTestClient.CreateFolderInRootAsync(httpClient, "Docs");
        var sub = await TusTestClient.CreateFolderAsync(httpClient, docs.Id, "Sub");
        await TusTestClient.CreateFolderAsync(httpClient, docs.Id, "Empty");
        await FileOperationTests.UploadAsync(httpClient, docs.Id, "a.txt", "abc"u8.ToArray());
        await FileOperationTests.UploadAsync(httpClient, sub.Id, "b.txt", "def"u8.ToArray());
        var deleted = await FileOperationTests.UploadAsync(httpClient, sub.Id, "deleted.txt", "x"u8.ToArray());
        var single = await FileOperationTests.UploadAsync(httpClient, null, "c.txt", "ghi"u8.ToArray());
        await FileOperationTests.DeleteAsync(httpClient, deleted.Id);

        var (selection, selectionName) = await GetZipAsync(httpClient, $"/api/ebyte.fily.files/zip?ids={docs.Id}&ids={single.Id}");
        var (folder, folderName) = await GetZipAsync(httpClient, $"/api/ebyte.fily.files/zip?ids={docs.Id}");
        using var none = await httpClient.GetAsync("/api/ebyte.fily.files/zip");
        using var unknown = await httpClient.GetAsync($"/api/ebyte.fily.files/zip?ids={Guid.NewGuid()}");

        Assert.Equal(["Docs/", "Docs/Empty/", "Docs/Sub/", "Docs/Sub/b.txt", "Docs/a.txt", "c.txt"], selection.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(("abc", "def", "ghi"), (selection["Docs/a.txt"], selection["Docs/Sub/b.txt"], selection["c.txt"]));
        Assert.Equal("download.zip", selectionName);
        Assert.Equal(5, folder.Count);
        Assert.Equal("Docs.zip", folderName);
        await ProblemTests.AssertProblemAsync(none, 400, "fily.invalid-input");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    /// <summary>
    /// Through a link, the archive holds what the creator may share and nothing outside the link; a
    /// locked link stays locked.
    /// </summary>
    [Fact]
    public async Task ZipsWhatALinkShares()
    {
        using var filyTestServer = new FilyTestServer();
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        using var visitor = filyTestServer.CreateClient();
        visitor.DefaultRequestHeaders.Add(TestAuthenticationHandler.AnonymousHeader, "1");
        var bobId = (await AccessTests.GetUserIdAsync(bob)).ToString();
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var secret = await TusTestClient.CreateFolderAsync(ada, projects.Id, "Secret");
        var outside = await FileOperationTests.UploadAsync(ada, null, "outside.txt", "o"u8.ToArray());
        await FileOperationTests.UploadAsync(ada, projects.Id, "plan.txt", "p"u8.ToArray());
        await FileOperationTests.UploadAsync(ada, secret.Id, "s.txt", "s"u8.ToArray());
        await AccessTests.SetAccessAsync(ada, projects.Id, "User", bobId, "Share");
        await AccessTests.SetAccessAsync(ada, secret.Id, "User", bobId, "Read");
        var link = await ShareLinkTests.SetLinkAsync(bob, projects.Id, new { passwordRequired = false });
        var locked = await ShareLinkTests.SetLinkAsync(ada, secret.Id, new { passwordRequired = true, password = "correct-horse" });

        var (shared, _) = await GetZipAsync(visitor, $"{link.Api}/zip?ids={projects.Id}");
        using var notInLink = await visitor.GetAsync($"{link.Api}/zip?ids={outside.Id}");
        using var lockedZip = await visitor.GetAsync($"{locked.Api}/zip?ids={secret.Id}");

        Assert.Equal(["Projects/", "Projects/plan.txt"], shared.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.NotFound, notInLink.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, lockedZip.StatusCode);
    }

    /// <summary>
    /// A file over 4 GiB goes into the streamed archive as ZIP64, and an entry after it is still found.
    /// The bytes are zeros made on the fly, so the test needs about 4 GiB of disk for the archive, no memory.
    /// </summary>
    [Fact]
    public async Task WritesZip64ForFilesOver4GiB()
    {
        const long Size = (4L << 30) + 4321;
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();
        httpClient.Timeout = TimeSpan.FromMinutes(5);
        var folder = await TusTestClient.CreateFolderInRootAsync(httpClient, "Big");
        await FileOperationTests.UploadAsync(httpClient, folder.Id, "z-after.txt", "after"u8.ToArray());
        var now = DateTimeOffset.UtcNow;
        var bigFile = new Node(Guid.NewGuid(), folder.Id, folder.OwnerId, NodeKind.File, "big.bin", Size, filyTestServer.BlobStore.AddZeros(Size), now, now);
        Assert.True(await filyTestServer.MetadataStore.TryAddNodeAsync(bigFile, CancellationToken.None));
        var zipPath = Path.Combine(Directory.CreateTempSubdirectory("fily-zip64-").FullName, "big.zip");
        try
        {
            using (var httpResponseMessage = await httpClient.GetAsync($"/api/ebyte.fily.files/zip?ids={folder.Id}", HttpCompletionOption.ResponseHeadersRead))
            {
                Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
                await using var fileStream = File.Create(zipPath);
                await httpResponseMessage.Content.CopyToAsync(fileStream);
            }

            await using var zipArchive = await ZipFile.OpenReadAsync(zipPath);
            Assert.Equal(Size, zipArchive.GetEntry("Big/big.bin")!.Length);
            await using var after = await zipArchive.GetEntry("Big/z-after.txt")!.OpenAsync();
            Assert.Equal("after", await new StreamReader(after).ReadToEndAsync());
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(zipPath)!, true);
        }
    }

    private static async Task<(Dictionary<string, string> Entries, string? FileName)> GetZipAsync(HttpClient httpClient, string url)
    {
        using var httpResponseMessage = await httpClient.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, httpResponseMessage.StatusCode);
        Assert.Equal("application/zip", httpResponseMessage.Content.Headers.ContentType?.MediaType);
        await using var zipArchive = new ZipArchive(new MemoryStream(await httpResponseMessage.Content.ReadAsByteArrayAsync()));
        var entries = new Dictionary<string, string>();
        foreach (var zipArchiveEntry in zipArchive.Entries)
        {
            await using var entryStream = await zipArchiveEntry.OpenAsync();
            entries[zipArchiveEntry.FullName] = await new StreamReader(entryStream).ReadToEndAsync();
        }

        return (entries, httpResponseMessage.Content.Headers.ContentDisposition?.FileNameStar);
    }
}
