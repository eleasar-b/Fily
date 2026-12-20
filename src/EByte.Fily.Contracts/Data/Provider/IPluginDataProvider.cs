using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>
/// Keeps the data of every plug-in's <see cref="IPluginDataStore"/>. The database plug-in implements
/// it; the host checks keys, versions and queries and turns items into JSON before they get here, so a
/// new database plug-in at once supports every plug-in's data.
/// </summary>
/// <remarks>
/// Keep each collection in a table of its own, named from <see cref="DataCollectionSchema.PluginKey"/>
/// and <see cref="DataCollectionSchema.Name"/>, with the key, the version, the JSON and one column per
/// index that the database computes from the JSON, so indexes added later also cover old items. Create
/// tables, columns and indexes on first use; several pods may do so at the same time.
/// </remarks>
[FilyRole("Fily.PluginData", "Plug-in data", RoleCardinality.ExactlyOne)]
[HostOnly]
public interface IPluginDataProvider
{
    /// <summary>Reads one item.</summary>
    /// <param name="collection">The collection.</param>
    /// <param name="key">The item's key.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The item, or <see langword="null"/> if there is none.</returns>
    Task<StoredData?> GetAsync(DataCollectionSchema collection, string key, CancellationToken cancellationToken);

    /// <summary>Runs writes in order in one transaction; on any conflict none of them is kept.</summary>
    /// <param name="writes">The writes, all of one plug-in.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>
    /// For each write, the item's new version; for a removal, the version the item had, or <c>0</c> if
    /// there was none.
    /// </returns>
    /// <exception cref="DataConflictException">An expected version did not match, or a unique index already has the value.</exception>
    Task<IReadOnlyList<long>> WriteAsync(IReadOnlyList<DataWrite> writes, CancellationToken cancellationToken);

    /// <summary>Reads one page of a query.</summary>
    /// <param name="collection">The collection.</param>
    /// <param name="dataQueryRequest">The query.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The page.</returns>
    /// <exception cref="ArgumentException">The cursor is not one this query returned.</exception>
    Task<StoredDataPage> QueryAsync(DataCollectionSchema collection, DataQueryRequest dataQueryRequest, CancellationToken cancellationToken);

    /// <summary>Counts the items that match all filters.</summary>
    /// <param name="collection">The collection.</param>
    /// <param name="filters">The conditions.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The number of items.</returns>
    Task<long> CountAsync(DataCollectionSchema collection, IReadOnlyList<DataFilter> filters, CancellationToken cancellationToken);
}
