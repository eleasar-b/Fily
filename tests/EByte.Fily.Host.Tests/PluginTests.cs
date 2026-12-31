using System.Buffers.Binary;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using EByte.Fily.Contracts.Coordination;
using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Host.DataProtection;
using EByte.Fily.Host.Tests.Fakes;
using EByte.Fily.Host.Uploads;
using EByte.Splicer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Uploads through the real plug-ins, loaded by Splicer from <c>artifacts/plugins</c>.</summary>
public sealed class PluginTests : IDisposable
{
    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>The file system blob store keeps the parts of an upload and serves the finished file.</summary>
    [Fact]
    public async Task UploadsWithTheFileSystemBlobStore()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(TestPlugins.FileSystemBlobs), Settings(), fakeMetadataAndLeases: true, fakeBlobs: false);
        using var httpClient = filyTestServer.CreateClient();
        var content = TusTestClient.RandomBytes(300_000);

        var location = await TusTestClient.CreateUploadAsync(httpClient, "video.mp4", content.Length);
        await TusTestClient.PatchAsync(httpClient, location, 0, content[..100_000]);
        await TusTestClient.PatchAsync(httpClient, location, 100_000, content[100_000..]);

        var file = Assert.Single(await TusTestClient.GetRootChildrenAsync(httpClient));
        Assert.Equal(content, await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
    }

    /// <summary>
    /// Two pods share PostgreSQL and the blob folder: an upload started on one finishes on the other,
    /// and both see the file.
    /// </summary>
    [PostgreSqlFact]
    public async Task ContinuesAnUploadOnAnotherPod()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        using var firstPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        using var secondPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        using var firstClient = firstPod.CreateClient();
        using var secondClient = secondPod.CreateClient();
        var content = TusTestClient.RandomBytes(200_000);
        var folder = await TusTestClient.CreateFolderInRootAsync(firstClient, "test-" + Guid.NewGuid().ToString("N"));

        var location = await TusTestClient.CreateUploadAsync(firstClient, "data.bin", content.Length, folder.Id);
        await TusTestClient.PatchAsync(firstClient, location, 0, content[..50_000]);
        Assert.Equal(50_000, await TusTestClient.HeadOffsetAsync(secondClient, location));
        await TusTestClient.PatchAsync(secondClient, location, 50_000, content[50_000..]);

        var file = Assert.Single((await firstClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{folder.Id}/children"))!);
        Assert.Equal(("data.bin", content.Length), (file.Name, file.Size));
        Assert.Equal(content, await firstClient.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
    }

    /// <summary>Search with PostgreSQL finds what a person may read and nothing else.</summary>
    [PostgreSqlFact]
    public async Task SearchesWithPostgreSql()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql), Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        await SearchTests.FindsOnlyWhatThePersonMayReadAsync(filyTestServer);
    }

    /// <summary>
    /// Accounts, grants, the directory and the quota check work with PostgreSQL: a group member
    /// uploads into a shared folder on one pod, and the owner's next upload on the other pod no
    /// longer fits.
    /// </summary>
    [PostgreSqlFact]
    public async Task EnforcesAccessAndQuotasAcrossPods()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        var settings = Settings();
        settings["Fily:Users:DefaultQuota"] = "1000";
        using var firstPod = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: false);
        using var secondPod = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: false);
        var unique = Guid.NewGuid().ToString("N");
        using var owner = TestUsers.CreateClient(firstPod, "owner-" + unique);
        using var member = TestUsers.CreateClient(secondPod, "member-" + unique, "group-" + unique);
        using var admin = TestUsers.CreateClient(secondPod, "admin-" + unique, TestUsers.AdminGroup);
        var ownerId = await AccessTests.GetUserIdAsync(owner);
        var folder = await TusTestClient.CreateFolderInRootAsync(owner, "Shared");
        var subfolder = await TusTestClient.CreateFolderAsync(owner, folder.Id, "Inner");
        await AccessTests.GetUserIdAsync(member);

        var group = Assert.Single((await owner.GetFromJsonAsync<DirectoryEntryResponse[]>("/api/directory?query=group-" + unique))!);
        await AccessTests.SetAccessAsync(owner, folder.Id, group.Kind, group.Id, "Write");
        var location = await TusTestClient.CreateUploadAsync(member, "a.bin", 600, folder.Id);
        await TusTestClient.PatchAsync(member, location, 0, TusTestClient.RandomBytes(600));
        using var notFitting = await owner.SendAsync(TusTestClient.CreateUploadRequest("b.bin", 500, null));
        var shared = Assert.Single((await member.GetFromJsonAsync<NodeResponse[]>("/api/ebyte.fily.files/shared"))!);
        var path = (await member.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{subfolder.Id}/path"))!;
        var adminUser = Assert.Single((await admin.GetFromJsonAsync<AdminUserPageResponse>("/api/admin/users"))!.Users, u => u.Id == ownerId);

        await ProblemTests.AssertProblemAsync(notFitting, 507, "fily.quota-exceeded");
        Assert.Equal((folder.Id, "Write"), (shared.Id, shared.Access));
        Assert.Equal([folder.Id, subfolder.Id], path.Select(n => n.Id));
        Assert.Equal(600, adminUser.Storage.TotalBytes);
    }

    /// <summary>The Recent and Share links pages' queries work with PostgreSQL, trash and shared folders included.</summary>
    [PostgreSqlFact]
    public async Task ListsRecentFilesAndShareLinks()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        using var filyTestServer = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        var unique = Guid.NewGuid().ToString("N");
        using var owner = TestUsers.CreateClient(filyTestServer, "owner-" + unique);
        using var member = TestUsers.CreateClient(filyTestServer, "member-" + unique);
        var memberId = await AccessTests.GetUserIdAsync(member);
        var team = await TusTestClient.CreateFolderInRootAsync(owner, "Team");
        var inner = await TusTestClient.CreateFolderAsync(owner, team.Id, "Inner");
        var old = await TusTestClient.CreateFolderAsync(owner, team.Id, "Old");
        await AccessTests.SetAccessAsync(owner, team.Id, "User", memberId.ToString(), "Share");

        var first = await FileOperationTests.UploadAsync(owner, inner.Id, "first.txt", "a"u8.ToArray());
        await Task.Delay(10);
        var second = await FileOperationTests.UploadAsync(member, null, "second.txt", "b"u8.ToArray());
        await FileOperationTests.UploadAsync(owner, old.Id, "gone.txt", "c"u8.ToArray());
        await FileOperationTests.DeleteAsync(owner, old.Id);
        await ShareLinkTests.SetLinkAsync(member, inner.Id, new { expires = (DateTimeOffset?)null, passwordRequired = false });
        var recent = (await member.GetFromJsonAsync<RecentFileResponse[]>("/api/ebyte.fily.files/recent"))!;
        var links = (await member.GetFromJsonAsync<ShareLinkOverviewResponse[]>("/api/ebyte.fily.files/links"))!;

        Assert.Equal([second.Id, first.Id], recent.Select(r => r.Id));
        Assert.Equal("Team/Inner", recent[1].Location);
        Assert.Equal((inner.Id, "Team"), (Assert.Single(links).NodeId, links[0].Location));
    }

    /// <summary>Uploads that start at the same moment on two pods never exceed the quota together.</summary>
    [PostgreSqlFact]
    public async Task ChecksTheQuotaOnceAtATimeAcrossPods()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        var settings = Settings();
        settings["Fily:Users:DefaultQuota"] = "1000";
        using var firstPod = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: false);
        using var secondPod = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: false);
        var subject = "racer-" + Guid.NewGuid().ToString("N");
        using var firstClient = TestUsers.CreateClient(firstPod, subject);
        using var secondClient = TestUsers.CreateClient(secondPod, subject);
        await AccessTests.GetUserIdAsync(firstClient);

        var httpResponseMessages = await Task.WhenAll(Enumerable.Range(0, 10).Select(async i =>
        {
            using var httpRequestMessage = TusTestClient.CreateUploadRequest($"{i}.bin", 300, null);
            return await (i % 2 == 0 ? firstClient : secondClient).SendAsync(httpRequestMessage);
        }));

        Assert.Equal(3, httpResponseMessages.Count(r => r.StatusCode == System.Net.HttpStatusCode.Created));
        Assert.All(httpResponseMessages, r => r.Dispose());

        // The cleanup's query runs against PostgreSQL and leaves these fresh uploads alone.
        await firstPod.Services.GetRequiredService<ExpiredUploadCleanup>().RunOnceAsync(CancellationToken.None);
        using var headRequest = TusTestClient.TusRequest(HttpMethod.Head, httpResponseMessages.First(r => r.StatusCode == System.Net.HttpStatusCode.Created).Headers.Location!.OriginalString);
        using var headResponse = await secondClient.SendAsync(headRequest);
        Assert.Equal(System.Net.HttpStatusCode.OK, headResponse.StatusCode);
    }

    /// <summary>
    /// Share links work across pods with PostgreSQL: a link created on one pod and unlocked on the other
    /// opens on the first, and changing its settings keeps its URL. The listing marks the link and counts the folder's items.
    /// </summary>
    [PostgreSqlFact]
    public async Task OpensShareLinksAcrossPods()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        await using var firstPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        await using var secondPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        using var owner = TestUsers.CreateClient(firstPod, "owner-" + Guid.NewGuid().ToString("N"));
        using var firstVisitor = firstPod.CreateClient();
        using var secondVisitor = secondPod.CreateClient();
        firstVisitor.DefaultRequestHeaders.Add(Fakes.TestAuthenticationHandler.AnonymousHeader, "1");
        secondVisitor.DefaultRequestHeaders.Add(Fakes.TestAuthenticationHandler.AnonymousHeader, "1");
        var folder = await TusTestClient.CreateFolderInRootAsync(owner, "Shared");
        using var subfolder = await owner.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{folder.Id}/children", new { name = "Inside" });

        using var created = await owner.PutAsJsonAsync($"/api/ebyte.fily.files/{folder.Id}/link", new { passwordRequired = true, password = "pw" });
        var link = (await created.Content.ReadFromJsonAsync<ShareLinkResponse>())!;
        using var changed = await owner.PutAsJsonAsync($"/api/ebyte.fily.files/{folder.Id}/link", new { expires = DateTimeOffset.UtcNow.AddDays(2), passwordRequired = true });
        var changedLink = (await changed.Content.ReadFromJsonAsync<ShareLinkResponse>())!;
        using var unlock = await secondVisitor.PostAsJsonAsync($"{link.Api}/unlock", new { password = "pw" });
        firstVisitor.DefaultRequestHeaders.Add("Cookie", unlock.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
        var share = await firstVisitor.GetFromJsonAsync<PublicShareResponse>(link.Api);
        var listed = Assert.Single((await owner.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{folder.ParentId}/children"))!, n => n.Id == folder.Id);

        Assert.Equal((link.Path, true), (changedLink.Path, changedLink.HasPassword));
        Assert.NotNull(changedLink.Expires);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, unlock.StatusCode);
        Assert.False(share!.Locked);
        Assert.Equal((true, 1), (listed.HasLink, listed.ItemCount));
    }

    /// <summary>A profile update from an old copy of an account keeps what an administrator set meanwhile.</summary>
    [PostgreSqlFact]
    public async Task KeepsAdministratorSettingsWhenTheProfileChanges()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(TestPlugins.PostgreSql), Settings(), fakeMetadataAndLeases: false, fakeBlobs: true);
        var userStore = filyTestServer.Services.GetRequiredService<PluginHost>().GetService<IUserStore>()!;
        var userAccount = await userStore.GetOrAddUserAsync(
            new UserAccount(Guid.NewGuid(), "test", "ada-" + Guid.NewGuid().ToString("N"), "Ada", null, [], false, false, Quota.Default, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow),
            CancellationToken.None);

        await userStore.SetDisabledAsync(userAccount.Id, true, CancellationToken.None);
        await userStore.SetQuotaAsync(userAccount.Id, Quota.Custom(5000), CancellationToken.None);
        await userStore.UpdateProfileAsync(userAccount with { Name = "Ada L.", Groups = ["staff"] }, CancellationToken.None);

        var stored = (await userStore.GetUserAsync(userAccount.Id, CancellationToken.None))!;
        Assert.Equal(("Ada L.", "staff", true, 5000L), (stored.Name, Assert.Single(stored.Groups), stored.IsDisabled, stored.Quota.Bytes!.Value));
    }

    /// <summary>The PostgreSQL plug-in records sessions and moves the account's last activity with them.</summary>
    [PostgreSqlFact]
    public async Task TracksSessionsWithPostgreSql()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(TestPlugins.PostgreSql), Settings(), fakeMetadataAndLeases: false, fakeBlobs: true);
        var userStore = filyTestServer.Services.GetRequiredService<PluginHost>().GetService<IUserStore>()!;

        await SessionScenario.AssertTracksSessionsAsync(userStore);
    }

    /// <summary>The PostgreSQL plug-in splits storage into files, trash and uploads as the quota counts it.</summary>
    [PostgreSqlFact]
    public async Task SplitsStorageUsageWithPostgreSql()
    {
        using var filyTestServer = new FilyTestServer(PluginDirectory(TestPlugins.PostgreSql), Settings(), fakeMetadataAndLeases: false, fakeBlobs: true);
        var metadataStore = filyTestServer.Services.GetRequiredService<PluginHost>().GetService<IMetadataStore>()!;

        await StorageUsageScenario.AssertSplitsStorageAsync(metadataStore);
    }

    /// <summary>A lease is exclusive within a pod and across pods, and free again once disposed.</summary>
    [PostgreSqlFact]
    public async Task LeasesAreExclusiveAcrossPods()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        await using var firstPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        await using var secondPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        var firstLeases = firstPod.Services.GetRequiredService<PluginHost>().GetService<ILeaseProvider>()!;
        var secondLeases = secondPod.Services.GetRequiredService<PluginHost>().GetService<ILeaseProvider>()!;
        var name = "test:" + Guid.NewGuid().ToString("N");

        var lease = await firstLeases.TryAcquireAsync(name, CancellationToken.None);
        Assert.NotNull(lease);
        Assert.Null(await firstLeases.TryAcquireAsync(name, CancellationToken.None));
        Assert.Null(await secondLeases.TryAcquireAsync(name, CancellationToken.None));

        await lease.DisposeAsync();
        await using var secondLease = await secondLeases.TryAcquireAsync(name, CancellationToken.None);
        Assert.NotNull(secondLease);
    }

    /// <summary>
    /// When the database ends the session that holds a lease, the holder is told within seconds and
    /// another pod can take the lease.
    /// </summary>
    [PostgreSqlFact]
    public async Task TellsTheHolderWhenALeaseIsLost()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        await using var firstPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        await using var secondPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        var firstLeases = firstPod.Services.GetRequiredService<PluginHost>().GetService<ILeaseProvider>()!;
        var secondLeases = secondPod.Services.GetRequiredService<PluginHost>().GetService<ILeaseProvider>()!;
        var name = "test:" + Guid.NewGuid().ToString("N");
        await using var lease = await firstLeases.TryAcquireAsync(name, CancellationToken.None);
        Assert.NotNull(lease);
        var lost = new TaskCompletionSource();
        lease.Lost.Register(lost.SetResult);

        await using (var npgsqlConnection = new NpgsqlConnection(PostgreSqlFactAttribute.ConnectionString))
        {
            await npgsqlConnection.OpenAsync();
            // Ends only the connection that holds this lease: other tests running at the same time hold
            // advisory locks too (migrations, plug-in data schema), and ending theirs made them fail.
            // The key is computed as PostgreSqlLeaseProvider does; a bigint lock is split into classid and objid.
            var key = BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
            await using var npgsqlCommand = new NpgsqlCommand(
                "select pg_terminate_backend(pid) from pg_locks where locktype = 'advisory' and objsubid = 1 and classid::bigint = $1 and objid::bigint = $2",
                npgsqlConnection);
            npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = (long)(uint)(key >> 32) });
            npgsqlCommand.Parameters.Add(new NpgsqlParameter { Value = (long)(uint)key });
            Assert.Equal(true, await npgsqlCommand.ExecuteScalarAsync());
        }

        await lost.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await using var secondLease = await secondLeases.TryAcquireAsync(name, CancellationToken.None);
        Assert.NotNull(secondLease);
    }

    /// <summary>
    /// Two pods share the Data Protection keys through PostgreSQL, so a session cookie that one pod
    /// protected is valid on the other. The table holds no key material in plain text, and an
    /// expired key from before Fily encrypted keys is deleted.
    /// </summary>
    [PostgreSqlFact]
    public async Task SharesDataProtectionKeysAcrossPods()
    {
        var unencryptedKeys = new InMemoryXmlRepository();
        DataProtectionTests.ProtectWithUnencryptedKeys(unencryptedKeys, "before");
        var expiredKey = unencryptedKeys.GetAllElements().Single(e => (DateTimeOffset)e.Element("expirationDate")! < DateTimeOffset.UtcNow);
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        await using var firstPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        await using var secondPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        var purpose = "test-" + Guid.NewGuid().ToString("N");

        var protectedText = firstPod.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose).Protect("session");
        var text = secondPod.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose).Unprotect(protectedText);

        Assert.Equal("session", text);
        await ExecuteAsync("insert into fily_data_protection_keys (friendly_name, xml) values ('expired', @xml)", ("xml", expiredKey.ToString()));
        await secondPod.Services.GetServices<IHostedService>().OfType<DataProtectionKeyMaintenance>().Single().RunOnceAsync(waitForLease: true, CancellationToken.None);
        Assert.Equal(0L, await ExecuteAsync("select count(*) from fily_data_protection_keys where xml like '%masterKey%'"));
        Assert.NotEqual(0L, await ExecuteAsync("select count(*) from fily_data_protection_keys where xml like '%encryptedKey%'"));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    /// <summary>
    /// PostgreSQL copies a folder tree in one statement: every folder and file below it except what is in the
    /// trash, with the target's owner, the same blobs, and a quota check on the whole copy.
    /// </summary>
    [PostgreSqlFact]
    public async Task CopiesFolderTreesInOneStep()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        var settings = Settings();
        settings["Fily:Users:DefaultQuota"] = "1500";
        await using var firstPod = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: false);
        await using var secondPod = new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: false);
        var subject = "copier-" + Guid.NewGuid().ToString("N");
        using var firstClient = TestUsers.CreateClient(firstPod, subject);
        using var secondClient = TestUsers.CreateClient(secondPod, subject);
        var top = await TusTestClient.CreateFolderInRootAsync(firstClient, "Tree");
        for (var i = 0; i < 5; i++)
        {
            var child = await TusTestClient.CreateFolderAsync(firstClient, top.Id, $"Child {i}");
            for (var j = 0; j < 5; j++)
            {
                await TusTestClient.CreateFolderAsync(firstClient, child.Id, $"Grandchild {j}");
            }
        }

        var file = await FileOperationTests.UploadAsync(firstClient, top.Id, "a.bin", TusTestClient.RandomBytes(600));
        var deleted = await TusTestClient.CreateFolderAsync(firstClient, top.Id, "Deleted");
        await TusTestClient.CreateFolderAsync(firstClient, deleted.Id, "Inside deleted");
        await FileOperationTests.DeleteAsync(firstClient, deleted.Id);

        var copy = await FileOperationTests.CopyAsync(secondClient, top.Id, top.ParentId!.Value);
        using var overQuota = await secondClient.PostAsJsonAsync($"/api/ebyte.fily.files/{top.Id}/copy", new { parentId = top.ParentId });
        var copiedCount = await ExecuteAsync("""
            with recursive tree as (select id from fily_nodes where id = @id union all select n.id from fily_nodes n join tree on n.parent_id = tree.id)
            select count(*) from tree
            """, ("id", copy.Id));
        var copiedFile = Assert.Single((await firstClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{copy.Id}/children"))!, n => n.Kind == "File");

        Assert.Equal("Tree (2)", copy.Name);
        Assert.Equal(1L + 5 + 25 + 1, copiedCount);
        Assert.Equal(System.Net.HttpStatusCode.InsufficientStorage, overQuota.StatusCode);
        Assert.Equal(await firstClient.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"), await firstClient.GetByteArrayAsync($"/api/ebyte.fily.files/{copiedFile.Id}/content"));
    }

    /// <summary>
    /// Moves, copies and the trash work across pods with PostgreSQL: of two folders moved into each other at
    /// once only one moves, a copy shares its blob, and the cleanup deletes a blob once no node uses it.
    /// </summary>
    [PostgreSqlFact]
    public async Task MovesCopiesAndDeletesAcrossPods()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        var manualTimeProvider = new Fakes.ManualTimeProvider();
        await using var firstPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false) { TimeProvider = manualTimeProvider };
        await using var secondPod = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false) { TimeProvider = manualTimeProvider };
        var subject = "mover-" + Guid.NewGuid().ToString("N");
        using var firstClient = TestUsers.CreateClient(firstPod, subject);
        using var secondClient = TestUsers.CreateClient(secondPod, subject);
        var left = await TusTestClient.CreateFolderInRootAsync(firstClient, "Left");
        var right = await TusTestClient.CreateFolderInRootAsync(firstClient, "Right");
        var file = await FileOperationTests.UploadAsync(firstClient, left.Id, "a.bin", TusTestClient.RandomBytes(1000));

        var copy = await FileOperationTests.CopyAsync(secondClient, file.Id, right.Id);
        var moves = await Task.WhenAll(
            firstClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{left.Id}", new { parentId = right.Id }),
            secondClient.PatchAsJsonAsync($"/api/ebyte.fily.files/{right.Id}", new { parentId = left.Id }));
        Assert.Single(moves, m => m.StatusCode == System.Net.HttpStatusCode.NoContent);
        Assert.All(moves, m => m.Dispose());

        await FileOperationTests.DeleteAsync(firstClient, file.Id);
        var trashItem = Assert.Single((await secondClient.GetFromJsonAsync<TrashItemResponse[]>("/api/ebyte.fily.files/trash"))!);
        using var removed = await secondClient.DeleteAsync($"/api/ebyte.fily.files/trash/{trashItem.Id}");
        manualTimeProvider.Advance(TimeSpan.FromHours(2));
        var storageCleanup = firstPod.Services.GetRequiredService<Storage.StorageCleanup>();
        var keptForTheCopy = await storageCleanup.RunOnceAsync(CancellationToken.None);
        await FileOperationTests.DeleteAsync(secondClient, copy.Id);
        using var emptied = await firstClient.DeleteAsync("/api/ebyte.fily.files/trash");
        manualTimeProvider.Advance(TimeSpan.FromHours(2));
        var deleted = await storageCleanup.RunOnceAsync(CancellationToken.None);

        Assert.Equal(file.Id, trashItem.Id);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(0, keptForTheCopy.BlobCount);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, emptied.StatusCode);
        Assert.Equal(1, deleted.BlobCount);
        Assert.Empty(Directory.GetFiles(Path.Combine(_workDirectory, "blobs", "blobs")));
    }

    /// <summary>
    /// With PostgreSQL, replacing a file's content orphans its old blob only once no copy uses it, and a
    /// ZIP download holds the tree below a folder without the trash.
    /// </summary>
    [PostgreSqlFact]
    public async Task ReplacesAndZipsWithPostgreSql()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql);
        await using var filyTestServer = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false);
        using var httpClient = TestUsers.CreateClient(filyTestServer, "replacer-" + Guid.NewGuid().ToString("N"));
        var folder = await TusTestClient.CreateFolderInRootAsync(httpClient, "Docs");
        var sub = await TusTestClient.CreateFolderAsync(httpClient, folder.Id, "Sub");
        var deleted = await TusTestClient.CreateFolderAsync(httpClient, sub.Id, "Deleted");
        await TusTestClient.CreateFolderAsync(httpClient, deleted.Id, "Inside deleted");
        await FileOperationTests.DeleteAsync(httpClient, deleted.Id);
        var file = await FileOperationTests.UploadAsync(httpClient, sub.Id, "a.txt", "abc"u8.ToArray());
        var copy = await FileOperationTests.CopyAsync(httpClient, file.Id, folder.Id);
        var sharedBlobId = (string)(await ExecuteAsync("select blob_id from fily_nodes where id = @id", ("id", file.Id)))!;
        const string IsOrphaned = "select count(*) from fily_orphaned_blobs where blob_id = @blobId";

        await ReplaceTests.ReplaceAsync(httpClient, file.Id, "hello"u8.ToArray());
        var orphanedWhileCopied = await ExecuteAsync(IsOrphaned, ("blobId", sharedBlobId));
        await ReplaceTests.ReplaceAsync(httpClient, copy.Id, "world"u8.ToArray());
        var orphanedAfterwards = await ExecuteAsync(IsOrphaned, ("blobId", sharedBlobId));
        using var zipResponse = await httpClient.GetAsync($"/api/ebyte.fily.files/zip?ids={folder.Id}");
        await using var zipArchive = new System.IO.Compression.ZipArchive(new MemoryStream(await zipResponse.Content.ReadAsByteArrayAsync()));

        Assert.Equal("hello"u8.ToArray(), await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{file.Id}/content"));
        Assert.Equal("world"u8.ToArray(), await httpClient.GetByteArrayAsync($"/api/ebyte.fily.files/{copy.Id}/content"));
        Assert.Equal((0L, 1L), (orphanedWhileCopied, orphanedAfterwards));
        Assert.Equal(["Docs/", "Docs/Sub/", "Docs/Sub/a.txt", "Docs/a.txt"], zipArchive.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// With PostgreSQL, an image's thumbnail is recorded for its blob, and once the image is removed for good the
    /// cleanup deletes the image's blob and then the thumbnail's.
    /// </summary>
    [PostgreSqlFact]
    public async Task DeletesThumbnailsWithTheirImagesWithPostgreSql()
    {
        var pluginDirectory = PluginDirectory(TestPlugins.FileSystemBlobs, TestPlugins.PostgreSql, TestPlugins.Thumbnails);
        var manualTimeProvider = new Fakes.ManualTimeProvider();
        await using var filyTestServer = new FilyTestServer(pluginDirectory, Settings(), fakeMetadataAndLeases: false, fakeBlobs: false) { TimeProvider = manualTimeProvider };
        using var httpClient = TestUsers.CreateClient(filyTestServer, "photographer-" + Guid.NewGuid().ToString("N"));
        var image = await FileOperationTests.UploadAsync(httpClient, null, "photo.png", TestImages.Png600By400);
        using (var thumbnail = await httpClient.GetAsync($"/api/ebyte.fily.files/{image.Id}/thumbnail"))
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, thumbnail.StatusCode);
        }

        var blobId = (string)(await ExecuteAsync("select blob_id from fily_nodes where id = @id", ("id", image.Id)))!;
        var thumbnailBlobId = (string)(await ExecuteAsync("select thumbnail_blob_id from fily_thumbnails where blob_id = @blobId", ("blobId", blobId)))!;
        await FileOperationTests.DeleteAsync(httpClient, image.Id);
        using var removed = await httpClient.DeleteAsync($"/api/ebyte.fily.files/trash/{image.Id}");
        manualTimeProvider.Advance(TimeSpan.FromHours(2));
        var storageCleanup = filyTestServer.Services.GetRequiredService<Storage.StorageCleanup>();
        await storageCleanup.RunOnceAsync(CancellationToken.None);
        var thumbnailQueued = await ExecuteAsync("select count(*) from fily_orphaned_blobs where blob_id = @blobId", ("blobId", thumbnailBlobId));
        await storageCleanup.RunOnceAsync(CancellationToken.None);

        Assert.Equal(System.Net.HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(1L, thumbnailQueued);
        Assert.Equal(0L, await ExecuteAsync("select count(*) from fily_thumbnails where blob_id = @blobId", ("blobId", blobId)));
        Assert.Empty(Directory.GetFiles(Path.Combine(_workDirectory, "blobs", "blobs")));
    }

    private static async Task<object?> ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var npgsqlConnection = new NpgsqlConnection(PostgreSqlFactAttribute.ConnectionString);
        await npgsqlConnection.OpenAsync();
        await using var npgsqlCommand = new NpgsqlCommand(sql, npgsqlConnection);
        foreach (var (name, value) in parameters)
        {
            npgsqlCommand.Parameters.AddWithValue(name, value);
        }

        return await npgsqlCommand.ExecuteScalarAsync();
    }

    private Dictionary<string, string> Settings()
    {
        return new Dictionary<string, string>
        {
            ["Fily:FileSystemBlobs:RootPath"] = Path.Combine(_workDirectory, "blobs"),
            ["Fily:PostgreSql:ConnectionString"] = PostgreSqlFactAttribute.ConnectionString ?? string.Empty,
        };
    }

    private string PluginDirectory(params string[] pluginNames)
    {
        return TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), [TestPlugins.Files, .. pluginNames]);
    }
}
