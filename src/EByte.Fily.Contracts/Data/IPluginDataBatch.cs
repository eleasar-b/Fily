namespace EByte.Fily.Contracts.Data;

/// <summary>Collects the writes of <see cref="IPluginDataStore.ExecuteBatchAsync"/>; they run in the order added.</summary>
public interface IPluginDataBatch
{
    /// <summary>Adds or replaces an item, as <see cref="IPluginDataCollection{T}.PutAsync"/> does.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="dataCollection">The collection.</param>
    /// <param name="value">The item.</param>
    /// <param name="expectedVersion">As for <see cref="IPluginDataCollection{T}.PutAsync"/>.</param>
    void Put<T>(DataCollection<T> dataCollection, T value, long? expectedVersion);

    /// <summary>Removes an item, as <see cref="IPluginDataCollection{T}.DeleteAsync"/> does.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="dataCollection">The collection.</param>
    /// <param name="key">The item's key.</param>
    /// <param name="expectedVersion">As for <see cref="IPluginDataCollection{T}.DeleteAsync"/>.</param>
    void Delete<T>(DataCollection<T> dataCollection, string key, long? expectedVersion);
}
