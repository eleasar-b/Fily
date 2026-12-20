using EByte.Fily.Contracts.Data;
using EByte.Fily.Host.Roles;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>
/// The plug-in data store: every behavior runs against the in-memory fake and, when PostgreSQL is
/// available, against the PostgreSQL plug-in, so both keep the contract.
/// </summary>
public sealed class PluginDataTests : IDisposable
{
    private static readonly Guid _alice = Guid.Parse("a11ce000-0000-0000-0000-000000000001");
    private static readonly Guid _bob = Guid.Parse("b0b00000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset _monday = new(2026, 12, 14, 9, 0, 0, TimeSpan.FromHours(1));

    private readonly string _workDirectory = Directory.CreateTempSubdirectory("fily-tests-").FullName;

    /// <summary>Put, get and delete with versions, on the fake.</summary>
    [Fact]
    public async Task WritesWithVersionsInMemory()
    {
        await using var filyTestServer = new FilyTestServer();
        await WritesWithVersionsAsync(OpenStore(filyTestServer));
    }

    /// <summary>Put, get and delete with versions, on PostgreSQL.</summary>
    [PostgreSqlFact]
    public async Task WritesWithVersionsInPostgreSql()
    {
        await using var filyTestServer = PostgreSqlPod();
        await WritesWithVersionsAsync(OpenStore(filyTestServer));
    }

    /// <summary>Unique indexes and batches, on the fake.</summary>
    [Fact]
    public async Task KeepsUniqueIndexesAndBatchesInMemory()
    {
        await using var filyTestServer = new FilyTestServer();
        await KeepsUniqueIndexesAndBatchesAsync(OpenStore(filyTestServer));
    }

    /// <summary>Unique indexes and batches, on PostgreSQL.</summary>
    [PostgreSqlFact]
    public async Task KeepsUniqueIndexesAndBatchesInPostgreSql()
    {
        await using var filyTestServer = PostgreSqlPod();
        await KeepsUniqueIndexesAndBatchesAsync(OpenStore(filyTestServer));
    }

    /// <summary>Filters, sorting, paging and counting, on the fake.</summary>
    [Fact]
    public async Task QueriesInMemory()
    {
        await using var filyTestServer = new FilyTestServer();
        await QueriesAsync(OpenStore(filyTestServer));
    }

    /// <summary>Filters, sorting, paging and counting, on PostgreSQL.</summary>
    [PostgreSqlFact]
    public async Task QueriesInPostgreSql()
    {
        await using var filyTestServer = PostgreSqlPod();
        await QueriesAsync(OpenStore(filyTestServer));
    }

    /// <summary>Two plug-ins with a collection of the same name do not see each other's items.</summary>
    [PostgreSqlFact]
    public async Task KeepsPluginsApart()
    {
        await using var filyTestServer = PostgreSqlPod();
        var first = OpenStore(filyTestServer);
        var second = OpenStore(filyTestServer);
        await first.Collection(TestNoteData.Notes).PutAsync(Note("1", _alice, "one"), null, CancellationToken.None);

        Assert.Null(await second.Collection(TestNoteData.Notes).GetAsync("1", CancellationToken.None));
        Assert.Equal(0, await second.Collection(TestNoteData.Notes).Query().CountAsync(CancellationToken.None));
    }

    /// <summary>A cursor a client changed is refused as bad input, not as a failure of the store.</summary>
    [PostgreSqlFact]
    public async Task RefusesChangedCursors()
    {
        await using var filyTestServer = PostgreSqlPod();
        var notes = OpenStore(filyTestServer).Collection(TestNoteData.Notes);
        var changed = Convert.ToBase64String("""{"OrderBy":"size","Descending":false,"Key":"a","Value":"abc"}"""u8);

        await Assert.ThrowsAsync<ArgumentException>(() => notes.Query().OrderBy(TestNoteData.Size).After(changed).ToPageAsync(CancellationToken.None));
    }

    /// <summary>An index declared later, or with another type, covers the items stored before.</summary>
    [PostgreSqlFact]
    public async Task IndexesOldItemsWhenAnIndexIsAdded()
    {
        await using var filyTestServer = PostgreSqlPod();
        var pluginDataStore = OpenStore(filyTestServer);
        var plain = new DataCollection<TestNote>("evolving", note => note.Id);
        await pluginDataStore.Collection(plain).PutAsync(Note("1", _alice, "one") with { Size = 7 }, null, CancellationToken.None);
        await pluginDataStore.Collection(plain).PutAsync(Note("2", _bob, "two") with { Size = 9 }, null, CancellationToken.None);

        var indexed = new DataCollection<TestNote>("evolving", note => note.Id);
        var ownerId = indexed.AddIndex<Guid>("ownerId", unique: true);
        var page = await pluginDataStore.Collection(indexed).Query().Where(ownerId, _bob).ToPageAsync(CancellationToken.None);
        Assert.Equal(["2"], page.Items.Select(i => i.Key));
        await Assert.ThrowsAsync<DataConflictException>(() =>
        {
            return pluginDataStore.Collection(indexed).PutAsync(Note("3", _bob, "three"), null, CancellationToken.None);
        });

        // The same name as text instead of a Guid: the column is made again.
        var retyped = new DataCollection<TestNote>("evolving", note => note.Id);
        var ownerText = retyped.AddIndex<string>("ownerId");
        var prefixed = await pluginDataStore.Collection(retyped).Query().WhereStartsWith(ownerText, "a11ce").ToPageAsync(CancellationToken.None);
        Assert.Equal(["1"], prefixed.Items.Select(i => i.Key));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(_workDirectory, recursive: true);
    }

    private static async Task WritesWithVersionsAsync(IPluginDataStore pluginDataStore)
    {
        var notes = pluginDataStore.Collection(TestNoteData.Notes);
        Assert.Null(await notes.GetAsync("1", CancellationToken.None));

        var added = await notes.PutAsync(Note("1", _alice, "one"), 0, CancellationToken.None);
        Assert.Equal(1, added.Version);
        await Assert.ThrowsAsync<DataConflictException>(() => notes.PutAsync(Note("1", _alice, "one again"), 0, CancellationToken.None));

        var changed = await notes.PutAsync(Note("1", _alice, "one, changed") with { Due = _monday }, 1, CancellationToken.None);
        Assert.Equal(2, changed.Version);
        await Assert.ThrowsAsync<DataConflictException>(() => notes.PutAsync(Note("1", _alice, "stale"), 1, CancellationToken.None));

        var overwritten = await notes.PutAsync(Note("1", _alice, "one, overwritten") with { Due = _monday }, null, CancellationToken.None);
        Assert.Equal(3, overwritten.Version);
        var read = await notes.GetAsync("1", CancellationToken.None);
        Assert.Equal(new StoredItem<TestNote>("1", 3, Note("1", _alice, "one, overwritten") with { Due = _monday }), read);

        await Assert.ThrowsAsync<DataConflictException>(() => notes.DeleteAsync("1", 2, CancellationToken.None));
        Assert.True(await notes.DeleteAsync("1", 3, CancellationToken.None));
        Assert.False(await notes.DeleteAsync("1", null, CancellationToken.None));
        await Assert.ThrowsAsync<DataConflictException>(() => notes.DeleteAsync("1", 3, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => notes.GetAsync(string.Empty, CancellationToken.None));
    }

    private static async Task KeepsUniqueIndexesAndBatchesAsync(IPluginDataStore pluginDataStore)
    {
        var notes = pluginDataStore.Collection(TestNoteData.Notes);
        await notes.PutAsync(Note("1", _alice, "same"), null, CancellationToken.None);
        await Assert.ThrowsAsync<DataConflictException>(() => notes.PutAsync(Note("2", _alice, "same"), null, CancellationToken.None));

        // The second write conflicts, so the first is not kept either.
        await Assert.ThrowsAsync<DataConflictException>(() =>
        {
            return pluginDataStore.ExecuteBatchAsync(
                pluginDataBatch =>
                {
                    pluginDataBatch.Put(TestNoteData.Notes, Note("3", _bob, "three"), 0);
                    pluginDataBatch.Delete(TestNoteData.Notes, "1", 99);
                },
                CancellationToken.None);
        });
        Assert.Null(await notes.GetAsync("3", CancellationToken.None));

        await pluginDataStore.ExecuteBatchAsync(
            pluginDataBatch =>
            {
                pluginDataBatch.Delete(TestNoteData.Notes, "1", 1);
                pluginDataBatch.Put(TestNoteData.Notes, Note("2", _alice, "same"), 0);
            },
            CancellationToken.None);
        Assert.Null(await notes.GetAsync("1", CancellationToken.None));
        Assert.Equal("same", (await notes.GetAsync("2", CancellationToken.None))!.Value.Title);
    }

    private static async Task QueriesAsync(IPluginDataStore pluginDataStore)
    {
        var notes = pluginDataStore.Collection(TestNoteData.Notes);
        await notes.PutAsync(new TestNote("a", _alice, "apple", 3, true, _monday), null, CancellationToken.None);
        await notes.PutAsync(new TestNote("b", _alice, "apricot", 1, false, null), null, CancellationToken.None);
        await notes.PutAsync(new TestNote("c", _bob, "banana", 2, false, _monday.AddDays(2)), null, CancellationToken.None);
        await notes.PutAsync(new TestNote("d", _bob, "Avocado", 2, true, _monday.AddDays(1)), null, CancellationToken.None);
        await notes.PutAsync(new TestNote("e", _alice, "cherry", 5, false, null), null, CancellationToken.None);

        Assert.Equal(["a", "b", "e"], await KeysAsync(notes.Query().Where(TestNoteData.OwnerId, _alice)));
        Assert.Equal(["b", "e"], await KeysAsync(notes.Query().Where(TestNoteData.Due, null)));
        Assert.Equal(["a", "d"], await KeysAsync(notes.Query().Where(TestNoteData.Pinned, true)));
        Assert.Equal(["a", "c", "d"], await KeysAsync(notes.Query().WhereIn(TestNoteData.Size, [2, 3])));
        Assert.Equal([], await KeysAsync(notes.Query().WhereIn(TestNoteData.Size, [])));
        Assert.Equal(["a", "c", "e"], await KeysAsync(notes.Query().WhereGreaterThan(TestNoteData.Size, 1).WhereLessThanOrEqual(TestNoteData.Size, 5).WhereIn(TestNoteData.Title, ["apple", "banana", "cherry"])));
        Assert.Equal(["c", "d"], await KeysAsync(notes.Query().WhereGreaterThanOrEqual(TestNoteData.Due, _monday.AddDays(1))));
        Assert.Equal(["a"], await KeysAsync(notes.Query().WhereLessThan(TestNoteData.Due, _monday.AddHours(1))));
        // Ordinal: "Avocado" does not start with "a".
        Assert.Equal(["a", "b"], await KeysAsync(notes.Query().WhereStartsWith(TestNoteData.Title, "ap")));
        Assert.Equal(["a", "b"], await KeysAsync(notes.Query().WhereStartsWith(TestNoteData.Title, "a")));
        Assert.Equal(3, await notes.Query().Where(TestNoteData.OwnerId, _alice).CountAsync(CancellationToken.None));

        // Missing values last, equal values by key, in pages of two.
        Assert.Equal(["a", "d", "c", "b", "e"], await AllKeysAsync(notes.Query().OrderBy(TestNoteData.Due).Take(2)));
        Assert.Equal(["c", "d", "a", "b", "e"], await AllKeysAsync(notes.Query().OrderByDescending(TestNoteData.Due).Take(2)));
        Assert.Equal(["b", "c", "d", "a", "e"], await AllKeysAsync(notes.Query().OrderBy(TestNoteData.Size).Take(2)));
        Assert.Equal(["a", "b", "c", "d", "e"], await AllKeysAsync(notes.Query().Take(1)));

        // 100 ns ticks below a microsecond: the database must not round them away from the filter value.
        var precise = _monday.AddTicks(1_234_567);
        await notes.PutAsync(new TestNote("f", _bob, "fig", 0, false, precise), null, CancellationToken.None);
        Assert.Equal(["f"], await KeysAsync(notes.Query().Where(TestNoteData.Due, precise)));
        Assert.Equal(["f"], await KeysAsync(notes.Query().WhereGreaterThanOrEqual(TestNoteData.Due, precise).WhereLessThanOrEqual(TestNoteData.Due, precise)));

        var otherCollection = new DataCollection<TestNote>("other", note => note.Id);
        var otherIndex = otherCollection.AddIndex<Guid>("ownerId");
        Assert.Throws<ArgumentException>(() => notes.Query().Where(otherIndex, _alice));
    }

    private static async Task<List<string>> KeysAsync(IPluginDataQuery<TestNote> pluginDataQuery)
    {
        var page = await pluginDataQuery.ToPageAsync(CancellationToken.None);
        return [.. page.Items.Select(i => i.Key)];
    }

    private static async Task<List<string>> AllKeysAsync(IPluginDataQuery<TestNote> pluginDataQuery)
    {
        var keys = new List<string>();
        string? cursor = null;
        do
        {
            var page = await pluginDataQuery.After(cursor).ToPageAsync(CancellationToken.None);
            keys.AddRange(page.Items.Select(i => i.Key));
            cursor = page.NextCursor;
        }
        while (cursor is not null);
        return keys;
    }

    private static TestNote Note(string id, Guid ownerId, string title)
    {
        return new TestNote(id, ownerId, title, 0, false, null);
    }

    private static IPluginDataStore OpenStore(FilyTestServer filyTestServer)
    {
        // A key of its own per call, so runs against the same database never meet.
        return InfrastructureServiceCollectionExtensions.CreatePluginDataStore(filyTestServer.Services, "Fily.Test" + Guid.NewGuid().ToString("N"));
    }

    private FilyTestServer PostgreSqlPod()
    {
        var pluginDirectory = TestPlugins.CopyTo(Path.Combine(_workDirectory, "plugins"), TestPlugins.PostgreSql);
        var settings = new Dictionary<string, string>
        {
            ["Fily:PostgreSql:ConnectionString"] = PostgreSqlFactAttribute.ConnectionString ?? string.Empty,
        };
        return new FilyTestServer(pluginDirectory, settings, fakeMetadataAndLeases: false, fakeBlobs: true);
    }
}
