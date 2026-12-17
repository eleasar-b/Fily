using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Host.Data;

/// <summary>Checks keys and versions and makes the writes that reach the database plug-in.</summary>
internal static class PluginDataRules
{
    /// <summary>Makes the write that adds or replaces an item.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="dataCollection">The collection.</param>
    /// <param name="dataCollectionSchema">The collection's schema.</param>
    /// <param name="value">The item.</param>
    /// <param name="expectedVersion">Null, 0 for a free key, or the stored version.</param>
    /// <returns>The write.</returns>
    public static DataWrite CreatePut<T>(DataCollection<T> dataCollection, DataCollectionSchema dataCollectionSchema, T value, long? expectedVersion)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedVersion ?? 0, nameof(expectedVersion));
        var key = dataCollection.GetKey(value);
        ThrowIfInvalidKey(key);
        return new DataWrite(dataCollectionSchema, key, dataCollection.Serialize(value), expectedVersion);
    }

    /// <summary>Makes the write that removes an item.</summary>
    /// <param name="dataCollectionSchema">The collection's schema.</param>
    /// <param name="key">The item's key.</param>
    /// <param name="expectedVersion">Null, or the stored version.</param>
    /// <returns>The write.</returns>
    public static DataWrite CreateDelete(DataCollectionSchema dataCollectionSchema, string key, long? expectedVersion)
    {
        ThrowIfInvalidKey(key);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedVersion ?? 1, nameof(expectedVersion));
        return new DataWrite(dataCollectionSchema, key, null, expectedVersion);
    }

    /// <summary>Throws if a key is empty or too long.</summary>
    /// <param name="key">The key.</param>
    /// <exception cref="ArgumentException">The key is empty or longer than <see cref="DataCollection{T}.MaxKeyLength"/>.</exception>
    public static void ThrowIfInvalidKey(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length is 0 or > DataCollection<object>.MaxKeyLength)
        {
            throw new ArgumentException($"A key must have 1 to {DataCollection<object>.MaxKeyLength} characters.", nameof(key));
        }
    }
}
