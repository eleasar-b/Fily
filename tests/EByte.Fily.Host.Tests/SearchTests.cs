using System.Net;
using System.Net.Http.Json;
using EByte.Fily.Contracts.Search;
using EByte.Fily.Host.Tests.Fakes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the search, and of the Files plug-in's name search across own and shared files.</summary>
public sealed class SearchTests
{
    /// <summary>Search finds what a person may read and nothing else, with the metadata store in memory.</summary>
    [Fact]
    public async Task FindsOnlyWhatThePersonMayRead()
    {
        using var filyTestServer = new FilyTestServer();
        await FindsOnlyWhatThePersonMayReadAsync(filyTestServer);
    }

    /// <summary>An empty search text is refused.</summary>
    [Fact]
    public async Task RefusesAnEmptyText()
    {
        using var filyTestServer = new FilyTestServer();
        using var httpClient = filyTestServer.CreateClient();

        using var httpResponseMessage = await httpClient.GetAsync("/api/search?q=%20");

        Assert.Equal(HttpStatusCode.BadRequest, httpResponseMessage.StatusCode);
    }

    /// <summary>A provider that fails leaves out only its own results.</summary>
    [Fact]
    public async Task KeepsTheResultsOfTheOtherProvidersWhenOneFails()
    {
        using var filyTestServer = new FilyTestServer();
        using var withFailingProvider = filyTestServer.WithWebHostBuilder(webHostBuilder =>
            webHostBuilder.ConfigureTestServices(services => services.AddSingleton<ISearchProvider, FailingSearchProvider>()));
        using var httpClient = withFailingProvider.CreateClient();
        await TusTestClient.CreateFolderInRootAsync(httpClient, "Reports");

        var found = (await httpClient.GetFromJsonAsync<SearchResultResponse[]>("/api/search?q=report"))!;

        Assert.Equal("Reports", Assert.Single(found).Title);
    }

    /// <summary>
    /// The search scenario, for any store: own nodes at any depth, case-insensitively; a shared folder and what is below
    /// it, with only readable folders in the detail; nothing unshared, nothing in the trash; wildcards are plain text.
    /// </summary>
    internal static async Task FindsOnlyWhatThePersonMayReadAsync(FilyTestServer filyTestServer)
    {
        var unique = Guid.NewGuid().ToString("N");
        using var ada = TestUsers.CreateClient(filyTestServer, "ada-" + unique);
        using var bob = TestUsers.CreateClient(filyTestServer, "bob-" + unique, "team-" + unique);
        await AccessTests.GetUserIdAsync(bob);
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, $"Projects {unique}");
        var inner = await TusTestClient.CreateFolderAsync(ada, projects.Id, $"Inner {unique}");
        await TusTestClient.CreateFolderInRootAsync(ada, $"Private {unique}");
        var old = await TusTestClient.CreateFolderInRootAsync(ada, $"Old {unique}");
        await TusTestClient.CreateFolderAsync(ada, old.Id, $"Below old {unique}");
        var location = await TusTestClient.CreateUploadAsync(ada, $"Report {unique} 100%.txt", 3, inner.Id);
        await TusTestClient.PatchAsync(ada, location, 0, "abc"u8.ToArray());
        var single = await TusTestClient.CreateUploadAsync(ada, $"Single {unique}.txt", 3, projects.Id);
        await TusTestClient.PatchAsync(ada, single, 0, "abc"u8.ToArray());
        var singleFile = Assert.Single((await ada.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{projects.Id}/children"))!, n => n.Kind == "File");
        await AccessTests.SetAccessAsync(ada, inner.Id, "Group", "team-" + unique, "Read");
        await AccessTests.SetAccessAsync(ada, singleFile.Id, "Group", "team-" + unique, "Read");
        using (var trashed = await ada.DeleteAsync($"/api/ebyte.fily.files/{old.Id}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, trashed.StatusCode);
        }

        var adaFound = (await ada.GetFromJsonAsync<SearchResultResponse[]>($"/api/search?q={unique}"))!;
        var bobFound = (await bob.GetFromJsonAsync<SearchResultResponse[]>($"/api/search?q={unique.ToUpperInvariant()}"))!;
        var wildcard = (await ada.GetFromJsonAsync<SearchResultResponse[]>("/api/search?q=_"))!;

        Assert.Equal(
            [
                ("folder", $"Inner {unique}", $"My files/Projects {unique}", $"/files/{inner.Id}"),
                ("folder", $"Private {unique}", "My files", null),
                ("folder", $"Projects {unique}", "My files", $"/files/{projects.Id}"),
                ("file", $"Report {unique} 100%.txt", $"My files/Projects {unique}/Inner {unique}", $"/files/{inner.Id}"),
                ("file", $"Single {unique}.txt", $"My files/Projects {unique}", $"/files/{projects.Id}"),
            ],
            adaFound.Select(s => (s.Type, s.Title, s.Detail, s.Title.StartsWith("Private", StringComparison.Ordinal) ? null : s.Url)));
        Assert.Equal(
            [
                ($"Inner {unique}", $"Shared with me", $"/files/{inner.Id}", (string?)null),
                ($"Report {unique} 100%.txt", $"Shared with me/Inner {unique}", $"/files/{inner.Id}", null),
                ($"Single {unique}.txt", "Shared with me", $"/api/ebyte.fily.files/{singleFile.Id}/content", $"Single {unique}.txt"),
            ],
            bobFound.Select(s => (s.Title, s.Detail, s.Url, s.DownloadName)));
        Assert.Empty(wildcard);
    }
}
