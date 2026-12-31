using System.Net;
using System.Net.Http.Json;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Host.Storage;
using EByte.Fily.Host.Tests.Fakes;
using EByte.Splicer;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of thumbnails: the files plug-in keeps them, generator plug-ins make them.</summary>
public sealed class PreviewTests
{
    /// <summary>
    /// With the thumbnails plug-in, an uploaded image gets a WebP thumbnail of at most 256 pixels in the
    /// background, the listing says so, and a copy shares the thumbnail.
    /// </summary>
    [Fact]
    public async Task MakesAThumbnailAfterTheUpload()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.Thumbnails);
        using var httpClient = filyTestServer.CreateClient();
        var image = await FileOperationTests.UploadAsync(httpClient, null, "photo.png", TestImages.Png600By400);
        var other = await FileOperationTests.UploadAsync(httpClient, null, "notes.bin", "abc"u8.ToArray());

        var thumbnail = await WaitForThumbnailAsync(filyTestServer, image.Id);
        using var response = await httpClient.GetAsync($"/api/ebyte.fily.files/{image.Id}/thumbnail");
        var webp = await response.Content.ReadAsByteArrayAsync();
        var copy = await FileOperationTests.CopyAsync(httpClient, image.Id, image.ParentId!.Value);
        using var copyResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{copy.Id}/thumbnail");
        using var otherResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{other.Id}/thumbnail");

        Assert.Equal(("Fily.Thumbnails.Images", "image/webp"), (thumbnail.Generators, thumbnail.ContentType));
        Assert.True(image.HasThumbnail);
        Assert.False(other.HasThumbnail);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal((256, 171), TestImages.GetWebpSize(webp));
        Assert.Equal(webp, await copyResponse.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, otherResponse.StatusCode);
        // The image's blob, shared with the copy, the other file's blob and the thumbnail.
        Assert.Equal(3, filyTestServer.BlobStore.BlobCount);
    }

    /// <summary>The thumbnails plug-in renders a PDF's first page.</summary>
    [Fact]
    public async Task MakesThumbnailsOfPdfFiles()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.Thumbnails);
        using var httpClient = filyTestServer.CreateClient();
        var pdf = await FileOperationTests.UploadAsync(httpClient, null, "report.pdf", TestImages.Pdf600By300);
        var broken = await FileOperationTests.UploadAsync(httpClient, null, "broken.pdf", "%PDF-1.4 no"u8.ToArray());

        var thumbnail = await WaitForThumbnailAsync(filyTestServer, pdf.Id);
        using var response = await httpClient.GetAsync($"/api/ebyte.fily.files/{pdf.Id}/thumbnail");
        using var brokenResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{broken.Id}/thumbnail");

        Assert.Equal("Fily.Thumbnails.Pdf", thumbnail.Generators);
        Assert.Equal((256, 128), TestImages.GetWebpSize(await response.Content.ReadAsByteArrayAsync()));
        Assert.Equal(HttpStatusCode.NotFound, brokenResponse.StatusCode);
    }

    /// <summary>Audio files get their cover picture, OpenDocument files the preview their office suite stored.</summary>
    [Fact]
    public async Task MakesThumbnailsOfAudioAndOpenDocumentFiles()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.Thumbnails);
        using var httpClient = filyTestServer.CreateClient();
        var song = await FileOperationTests.UploadAsync(httpClient, null, "song.mp3", TestImages.CreateMp3WithCover());
        var letter = await FileOperationTests.UploadAsync(httpClient, null, "letter.odt", TestImages.CreateOdtWithPreview());
        var bare = await FileOperationTests.UploadAsync(httpClient, null, "bare.odt", "PK not a zip"u8.ToArray());

        var songThumbnail = await WaitForThumbnailAsync(filyTestServer, song.Id);
        var letterThumbnail = await WaitForThumbnailAsync(filyTestServer, letter.Id);
        using var songResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{song.Id}/thumbnail");
        using var letterResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{letter.Id}/thumbnail");
        using var bareResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{bare.Id}/thumbnail");

        Assert.Equal(("Fily.Thumbnails.AudioCovers", "Fily.Thumbnails.OpenDocument"), (songThumbnail.Generators, letterThumbnail.Generators));
        Assert.Equal((256, 171), TestImages.GetWebpSize(await songResponse.Content.ReadAsByteArrayAsync()));
        Assert.Equal((256, 171), TestImages.GetWebpSize(await letterResponse.Content.ReadAsByteArrayAsync()));
        Assert.Equal(HttpStatusCode.NotFound, bareResponse.StatusCode);
    }

    /// <summary>Text and source files get their first lines on a small page; binary content gets none.</summary>
    [Fact]
    public async Task MakesThumbnailsOfTextFiles()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.Thumbnails);
        using var httpClient = filyTestServer.CreateClient();
        var code = await FileOperationTests.UploadAsync(httpClient, null, "Program.cs", "if (a < b && c)\n{\n\treturn <b>;\n}\n"u8.ToArray());
        var binary = await FileOperationTests.UploadAsync(httpClient, null, "data.json", [0x7b, 0x00, 0x7d]);

        var thumbnail = await WaitForThumbnailAsync(filyTestServer, code.Id);
        using var response = await httpClient.GetAsync($"/api/ebyte.fily.files/{code.Id}/thumbnail");
        using var binaryResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{binary.Id}/thumbnail");

        Assert.Equal("Fily.Thumbnails.Text", thumbnail.Generators);
        Assert.Equal((192, 256), TestImages.GetWebpSize(await response.Content.ReadAsByteArrayAsync()));
        Assert.Equal(HttpStatusCode.NotFound, binaryResponse.StatusCode);
    }

    /// <summary>
    /// The generator with the highest priority goes first; when it fails, the next one's thumbnail is kept.
    /// A generator that answers anything but an image is ignored.
    /// </summary>
    [Fact]
    public async Task FallsBackToTheNextGenerator()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.FakeThumbnails);
        using var httpClient = filyTestServer.CreateClient();
        var fake = await FileOperationTests.UploadAsync(httpClient, null, "a.fake", "a"u8.ToArray());
        var evil = await FileOperationTests.UploadAsync(httpClient, null, "a.evil", "b"u8.ToArray());

        using var fakeResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{fake.Id}/thumbnail");
        using var evilResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{evil.Id}/thumbnail");

        Assert.Equal("image/png", fakeResponse.Content.Headers.ContentType!.MediaType);
        Assert.Equal("Test.General", await fakeResponse.Content.ReadAsStringAsync());
        Assert.Equal("Test.Failing,Test.General", (await WaitForThumbnailAsync(filyTestServer, fake.Id)).Generators);
        Assert.Equal(HttpStatusCode.NotFound, evilResponse.StatusCode);
    }

    /// <summary>
    /// When every generator throws, as when reading the blob fails for a moment, nothing is recorded: the
    /// pod leaves the file alone for 10 minutes and then tries again, instead of answering "no thumbnail"
    /// for good or retrying at every request.
    /// </summary>
    [Fact]
    public async Task TriesAgainLaterAfterEveryGeneratorFailed()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.FakeThumbnails);
        filyTestServer.TimeProvider = manualTimeProvider;
        using var httpClient = filyTestServer.CreateClient();
        var flaky = await FileOperationTests.UploadAsync(httpClient, null, "a.flaky", "a"u8.ToArray());
        var url = $"/api/ebyte.fily.files/{flaky.Id}/thumbnail";

        // The first attempt, in the background after the upload or by this request, fails.
        using var firstResponse = await httpClient.GetAsync(url);
        await Task.Delay(200);
        using var soonResponse = await httpClient.GetAsync(url);
        manualTimeProvider.Advance(TimeSpan.FromMinutes(11));
        using var laterResponse = await httpClient.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, soonResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, laterResponse.StatusCode);
        Assert.Equal("Test.Flaky", await laterResponse.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// While thumbnails of other files take every slot, a request does not wait for one longer than a few
    /// seconds: it answers 503, so the browser's connections stay free for the rest of the page.
    /// </summary>
    [Fact]
    public async Task AnswersBusyInsteadOfWaitingLong()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.FakeThumbnails);
        using var httpClient = filyTestServer.CreateClient();
        // Two uploads take both slots in the background.
        await FileOperationTests.UploadAsync(httpClient, null, "a.slow", "a"u8.ToArray());
        await FileOperationTests.UploadAsync(httpClient, null, "b.slow", "b"u8.ToArray());
        var waiting = await FileOperationTests.UploadAsync(httpClient, null, "c.slow", "c"u8.ToArray());

        using var response = await httpClient.GetAsync($"/api/ebyte.fily.files/{waiting.Id}/thumbnail");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("files.thumbnail-busy", await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Without a generator a file has no thumbnail. Once the thumbnails plug-in is unloaded, after each of
    /// its generators ran, it is gone completely and the thumbnail it made is dropped at the next request,
    /// its blob orphaned.
    /// </summary>
    [Fact]
    public async Task DropsThumbnailsWhenTheirGeneratorIsGone()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.Thumbnails);
        using var httpClient = filyTestServer.CreateClient();
        var image = await FileOperationTests.UploadAsync(httpClient, null, "photo.png", TestImages.Png600By400);
        var thumbnail = await WaitForThumbnailAsync(filyTestServer, image.Id);
        foreach (var (name, content) in new[] { ("a.pdf", TestImages.Pdf600By300), ("a.txt", "a"u8.ToArray()), ("a.mp3", TestImages.CreateMp3WithCover()), ("a.odt", TestImages.CreateOdtWithPreview()) })
        {
            var file = await FileOperationTests.UploadAsync(httpClient, null, name, content);
            Assert.NotNull((await WaitForThumbnailAsync(filyTestServer, file.Id)).ThumbnailBlobId);
        }

        // The test server finishes a request on this thread; yield so its frames do not keep the plug-in alive.
        await Task.Yield();
        var unloadResult = filyTestServer.Services.GetRequiredService<PluginHost>().Unload("EByte.Fily.Thumbnails");
        Assert.True(unloadResult.WaitForCollection(TimeSpan.FromSeconds(10)), string.Join(Environment.NewLine, unloadResult.DiagnoseLeaks()));
        using var response = await httpClient.GetAsync($"/api/ebyte.fily.files/{image.Id}/thumbnail");
        var listed = (await TusTestClient.GetRootChildrenAsync(httpClient)).Single(n => n.Id == image.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(listed.HasThumbnail);
        Assert.Null((await filyTestServer.MetadataStore.GetThumbnailAsync(thumbnail.BlobId, CancellationToken.None))!.ThumbnailBlobId);
        Assert.Contains(thumbnail.ThumbnailBlobId!, await filyTestServer.MetadataStore.GetOrphanedBlobsAsync(DateTimeOffset.MaxValue, 10, CancellationToken.None));
    }

    /// <summary>Once the image is removed for good, the cleanup deletes its blob and then its thumbnail's.</summary>
    [Fact]
    public async Task DeletesTheThumbnailWithItsImage()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.Thumbnails);
        filyTestServer.TimeProvider = manualTimeProvider;
        using var httpClient = filyTestServer.CreateClient();
        var image = await FileOperationTests.UploadAsync(httpClient, null, "photo.png", TestImages.Png600By400);
        await WaitForThumbnailAsync(filyTestServer, image.Id);

        await FileOperationTests.DeleteAsync(httpClient, image.Id);
        using (var removed = await httpClient.DeleteAsync($"/api/ebyte.fily.files/trash/{image.Id}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        }

        manualTimeProvider.Advance(TimeSpan.FromHours(2));
        var storageCleanup = filyTestServer.Services.GetRequiredService<StorageCleanup>();
        await storageCleanup.RunOnceAsync(CancellationToken.None);
        await storageCleanup.RunOnceAsync(CancellationToken.None);

        Assert.Equal(0, filyTestServer.BlobStore.BlobCount);
    }

    /// <summary>A share link serves thumbnails and says which files have one; damaged images have none and are not decoded again.</summary>
    [Fact]
    public async Task ServesThumbnailsThroughShareLinks()
    {
        await using var filyTestServer = FilyTestServer.WithPlugins(TestPlugins.Thumbnails);
        using var httpClient = filyTestServer.CreateClient();
        var folder = await TusTestClient.CreateFolderInRootAsync(httpClient, "Photos");
        var image = await FileOperationTests.UploadAsync(httpClient, folder.Id, "photo.png", TestImages.Png600By400);
        var broken = await FileOperationTests.UploadAsync(httpClient, folder.Id, "broken.png", "not a png"u8.ToArray());
        using (var createLink = await httpClient.PutAsJsonAsync($"/api/ebyte.fily.files/{folder.Id}/link", new { passwordRequired = false }))
        {
            Assert.Equal(HttpStatusCode.OK, createLink.StatusCode);
        }

        var link = (await httpClient.GetFromJsonAsync<ShareLinkResponse>($"/api/ebyte.fily.files/{folder.Id}/link"))!;
        var publicFolder = (await httpClient.GetFromJsonAsync<PublicFolderResponse>($"{link.Api}/folders/{folder.Id}"))!;
        using var publicResponse = await httpClient.GetAsync($"{link.Api}/files/{image.Id}/thumbnail");
        using var brokenResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/{broken.Id}/thumbnail");

        Assert.All(publicFolder.Children, c => Assert.True(c.HasThumbnail));
        Assert.Equal(HttpStatusCode.OK, publicResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, brokenResponse.StatusCode);
        Assert.Null((await WaitForThumbnailAsync(filyTestServer, broken.Id)).ThumbnailBlobId);
    }

    private static async Task<BlobThumbnail> WaitForThumbnailAsync(FilyTestServer filyTestServer, Guid fileId)
    {
        var blobId = (await filyTestServer.MetadataStore.GetNodeAsync(fileId, CancellationToken.None))!.BlobId!;
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (await filyTestServer.MetadataStore.GetThumbnailAsync(blobId, CancellationToken.None) is { } blobThumbnail)
            {
                return blobThumbnail;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("No thumbnail was recorded.");
    }
}
