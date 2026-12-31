using System.Net.Http.Json;
using EByte.Fily.Host.Tests.Fakes;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Tests of the Recent and Share links pages' API.</summary>
public sealed class OverviewPageTests
{
    /// <summary>
    /// Recent lists the person's own files and files shared with them, newest first; files in the trash
    /// and files of others that were not shared stay out. Folders the person may not read are not named.
    /// </summary>
    [Fact]
    public async Task ListsRecentFilesNewestFirst()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var adaId = await AccessTests.GetUserIdAsync(ada);
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var old = await TusTestClient.CreateFolderAsync(ada, projects.Id, "Old");
        var team = await TusTestClient.CreateFolderInRootAsync(bob, "Team");
        var sub = await TusTestClient.CreateFolderAsync(bob, team.Id, "Sub");
        await AccessTests.SetAccessAsync(bob, team.Id, "User", adaId.ToString(), "Read");

        var plan = await UploadAsync(ada, projects.Id, "plan.txt", manualTimeProvider);
        var notes = await UploadAsync(ada, null, "notes.txt", manualTimeProvider);
        var minutes = await UploadAsync(bob, sub.Id, "minutes.txt", manualTimeProvider);
        await UploadAsync(bob, null, "private.txt", manualTimeProvider);
        await UploadAsync(ada, old.Id, "deleted.txt", manualTimeProvider);
        await FileOperationTests.DeleteAsync(ada, old.Id);

        var recent = (await ada.GetFromJsonAsync<RecentFileResponse[]>("/api/ebyte.fily.files/recent"))!;

        Assert.Equal([minutes.Id, notes.Id, plan.Id], recent.Select(r => r.Id));
        Assert.Equal((sub.Id, "Team/Sub"), (recent[0].FolderId, recent[0].Location));
        Assert.Equal((projects.ParentId, ""), (recent[1].FolderId, recent[1].Location));
        Assert.Equal((projects.Id, "Projects"), (recent[2].FolderId, recent[2].Location));
    }

    /// <summary>
    /// Share links lists the links the person created, newest first, as long as they work: links on
    /// nodes in the trash or that the person may no longer share drop out, and others' links never show.
    /// </summary>
    [Fact]
    public async Task ListsTheLinksThePersonCreated()
    {
        var manualTimeProvider = new ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer { TimeProvider = manualTimeProvider };
        using var ada = filyTestServer.CreateClient();
        using var bob = TestUsers.CreateClient(filyTestServer, "bob");
        var adaId = await AccessTests.GetUserIdAsync(ada);
        var projects = await TusTestClient.CreateFolderInRootAsync(ada, "Projects");
        var report = await UploadAsync(ada, projects.Id, "report.txt", manualTimeProvider);
        var team = await TusTestClient.CreateFolderInRootAsync(bob, "Team");
        var bobsOwn = await TusTestClient.CreateFolderInRootAsync(bob, "Mine");
        await AccessTests.SetAccessAsync(bob, team.Id, "User", adaId.ToString(), "Share");
        var linkNone = new { expires = (DateTimeOffset?)null, passwordRequired = false };

        var projectsLink = await ShareLinkTests.SetLinkAsync(ada, projects.Id, linkNone);
        manualTimeProvider.Advance(TimeSpan.FromMinutes(1));
        await ShareLinkTests.SetLinkAsync(ada, report.Id, linkNone);
        manualTimeProvider.Advance(TimeSpan.FromMinutes(1));
        await ShareLinkTests.SetLinkAsync(ada, team.Id, linkNone);
        await ShareLinkTests.SetLinkAsync(bob, bobsOwn.Id, linkNone);
        var before = (await ada.GetFromJsonAsync<ShareLinkOverviewResponse[]>("/api/ebyte.fily.files/links"))!;
        await FileOperationTests.DeleteAsync(ada, report.Id);
        await AccessTests.SetAccessAsync(bob, team.Id, "User", adaId.ToString(), "Read");
        var after = (await ada.GetFromJsonAsync<ShareLinkOverviewResponse[]>("/api/ebyte.fily.files/links"))!;

        Assert.Equal([team.Id, report.Id, projects.Id], before.Select(l => l.NodeId));
        Assert.Equal((null, ""), (before[0].FolderId, before[0].Location));
        Assert.Equal((projects.Id, "Projects"), (before[1].FolderId, before[1].Location));
        Assert.Equal((projects.Id, projectsLink.Path), (Assert.Single(after).NodeId, after[0].Path));
    }

    private static async Task<NodeResponse> UploadAsync(HttpClient httpClient, Guid? folderId, string name, ManualTimeProvider manualTimeProvider)
    {
        manualTimeProvider.Advance(TimeSpan.FromMinutes(1));
        return await FileOperationTests.UploadAsync(httpClient, folderId, name, "x"u8.ToArray());
    }
}
