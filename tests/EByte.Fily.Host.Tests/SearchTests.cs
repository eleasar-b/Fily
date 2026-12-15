using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the name search across a person's own files and those shared with them.</summary>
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

        using var httpResponseMessage = await httpClient.GetAsync("/api/files/search?q=%20");

        Assert.Equal(HttpStatusCode.BadRequest, httpResponseMessage.StatusCode);
    }

    /// <summary>
    /// The search scenario, for any store: own nodes at any depth, case-insensitively; a shared folder and what is below
    /// it, with only readable folders in the location; nothing unshared, nothing in the trash; wildcards are plain text.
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
        await AccessTests.SetAccessAsync(ada, inner.Id, "Group", "team-" + unique, "Read");
        using (var trashed = await ada.DeleteAsync($"/api/files/{old.Id}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, trashed.StatusCode);
        }

        var adaFound = (await ada.GetFromJsonAsync<SearchItemDto[]>($"/api/files/search?q={unique}"))!;
        var bobFound = (await bob.GetFromJsonAsync<SearchItemDto[]>($"/api/files/search?q={unique.ToUpperInvariant()}"))!;
        var wildcard = (await ada.GetFromJsonAsync<SearchItemDto[]>("/api/files/search?q=_"))!;

        Assert.Equal(
            [($"Inner {unique}", "Folder", $"Projects {unique}"), ($"Private {unique}", "Folder", ""), ($"Projects {unique}", "Folder", ""),
                ($"Report {unique} 100%.txt", "File", $"Projects {unique}/Inner {unique}")],
            adaFound.Select(s => (s.Name, s.Kind, s.Location)));
        Assert.All(adaFound, s => Assert.Equal((false, "Manage"), (s.Shared, s.Access)));
        Assert.Equal(
            [($"Inner {unique}", "", true, "Read"), ($"Report {unique} 100%.txt", $"Inner {unique}", true, "Read")],
            bobFound.Select(s => (s.Name, s.Location, s.Shared, s.Access)));
        Assert.Empty(wildcard);
    }
}
