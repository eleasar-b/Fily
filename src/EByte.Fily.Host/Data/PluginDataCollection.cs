using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Host.Data;

/// <summary>One collection of a plug-in's data; turns items into JSON and back.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
internal sealed class PluginDataCollection<T> : IPluginDataCollection<T>
{
    private readonly DataCollection<T> _dataCollection;
    private readonly DataCollectionSchema _dataCollectionSchema;
    private readonly Func<IPluginDataProvider> _resolvePluginDataProvider;

    /// <summary>Creates the collection.</summary>
    /// <param name="dataCollection">The plug-in's declaration.</param>
    /// <param name="dataCollectionSchema">The collection as the database plug-in sees it.</param>
    /// <param name="resolvePluginDataProvider">Finds the database plug-in's provider.</param>
    public PluginDataCollection(DataCollection<T> dataCollection, DataCollectionSchema dataCollectionSchema, Func<IPluginDataProvider> resolvePluginDataProvider)
    {
        _dataCollection = dataCollection;
        _dataCollectionSchema = dataCollectionSchema;
        _resolvePluginDataProvider = resolvePluginDataProvider;
    }

    /// <inheritdoc />
    public async Task<StoredItem<T>?> GetAsync(string key, CancellationToken cancellationToken)
    {
        PluginDataRules.ThrowIfInvalidKey(key);
        var storedData = await _resolvePluginDataProvider().GetAsync(_dataCollectionSchema, key, cancellationToken);
        return storedData is null ? null : ToItem(_dataCollection, storedData);
    }

    /// <inheritdoc />
    public async Task<StoredItem<T>> PutAsync(T value, long? expectedVersion, CancellationToken cancellationToken)
    {
        var dataWrite = PluginDataRules.CreatePut(_dataCollection, _dataCollectionSchema, value, expectedVersion);
        var versions = await _resolvePluginDataProvider().WriteAsync([dataWrite], cancellationToken);
        return new StoredItem<T>(dataWrite.Key, versions[0], value);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(string key, long? expectedVersion, CancellationToken cancellationToken)
    {
        var dataWrite = PluginDataRules.CreateDelete(_dataCollectionSchema, key, expectedVersion);
        var versions = await _resolvePluginDataProvider().WriteAsync([dataWrite], cancellationToken);
        return versions[0] != 0;
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> Query()
    {
        return new PluginDataQuery<T>(_dataCollection, _dataCollectionSchema, _resolvePluginDataProvider);
    }

    /// <summary>Turns stored data into an item.</summary>
    /// <param name="dataCollection">The collection.</param>
    /// <param name="storedData">The stored data.</param>
    /// <returns>The item.</returns>
    public static StoredItem<T> ToItem(DataCollection<T> dataCollection, StoredData storedData)
    {
        return new StoredItem<T>(storedData.Key, storedData.Version, dataCollection.Deserialize(storedData.Json));
    }
}
