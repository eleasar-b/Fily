using EByte.Fily.Contracts.Metadata;
using EByte.Fily.Contracts.Uploads;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// One owner's files, trash and uploads, checked against a metadata store: the fake and the
/// PostgreSQL plug-in must split storage the same way.
/// </summary>
internal static class StorageUsageScenario
{
    /// <summary>Fills the store and checks the split.</summary>
    /// <param name="metadataStore">The store to check.</param>
    /// <returns>A task that completes when the checks pass.</returns>
    public static async Task AssertSplitsStorageAsync(IMetadataStore metadataStore)
    {
        var now = DateTimeOffset.UtcNow;
        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var home = await metadataStore.GetOrCreateHomeAsync(ownerId, CancellationToken.None);
        var otherHome = await metadataStore.GetOrCreateHomeAsync(otherOwnerId, CancellationToken.None);
        var folder = new Node(Guid.NewGuid(), home.Id, ownerId, NodeKind.Folder, "folder", 0, null, now, now);
        var earlierTrashed = File(folder.Id, ownerId, "c.bin", 5, now);
        Assert.True(await metadataStore.TryAddNodeAsync(folder, CancellationToken.None));
        Assert.True(await metadataStore.TryAddNodeAsync(File(home.Id, ownerId, "a.bin", 100, now), CancellationToken.None));
        Assert.True(await metadataStore.TryAddNodeAsync(File(folder.Id, ownerId, "b.bin", 30, now), CancellationToken.None));
        Assert.True(await metadataStore.TryAddNodeAsync(earlierTrashed, CancellationToken.None));
        Assert.True(await metadataStore.TryAddNodeAsync(File(otherHome.Id, otherOwnerId, "d.bin", 9, now), CancellationToken.None));
        await metadataStore.TrashNodeAsync(earlierTrashed.Id, ownerId, now, CancellationToken.None);
        await metadataStore.TrashNodeAsync(folder.Id, ownerId, now, CancellationToken.None);
        Assert.True(await metadataStore.TryAddUploadSessionAsync(Upload(ownerId, 7, now), null, CancellationToken.None));
        Assert.True(await metadataStore.TryAddUploadSessionAsync(Upload(ownerId, 1000, now - UploadSession.Lifetime - TimeSpan.FromMinutes(1)), null, CancellationToken.None));

        var usage = await metadataStore.GetStorageUsageAsync([ownerId], now, CancellationToken.None);
        var all = await metadataStore.GetStorageUsageAsync(null, now, CancellationToken.None);

        Assert.Equal(new StorageUsage(100, 35, 7), Assert.Single(usage).Value);
        Assert.Equal(142, usage[ownerId].TotalBytes);
        Assert.Equal(new StorageUsage(9, 0, 0), all[otherOwnerId]);
    }

    private static Node File(Guid parentId, Guid ownerId, string name, long size, DateTimeOffset now)
    {
        return new Node(Guid.NewGuid(), parentId, ownerId, NodeKind.File, name, size, "blob-" + Guid.NewGuid().ToString("N"), now, now);
    }

    private static UploadSession Upload(Guid ownerId, long length, DateTimeOffset lastActivity)
    {
        return new UploadSession(Guid.NewGuid(), length, "upload-" + Guid.NewGuid().ToString("N"), "", ownerId, ownerId, lastActivity, lastActivity);
    }
}
