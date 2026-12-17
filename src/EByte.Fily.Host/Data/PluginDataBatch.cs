using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Host.Data;

/// <summary>Collects and checks the writes of one batch.</summary>
internal sealed class PluginDataBatch : IPluginDataBatch
{
    private readonly PluginDataStore _pluginDataStore;
    private readonly List<DataWrite> _writes = [];

    /// <summary>Creates an empty batch.</summary>
    /// <param name="pluginDataStore">The store of the plug-in whose collections the batch writes to.</param>
    public PluginDataBatch(PluginDataStore pluginDataStore)
    {
        _pluginDataStore = pluginDataStore;
    }

    /// <summary>Gets the writes, in the order added.</summary>
    public IReadOnlyList<DataWrite> Writes => _writes;

    /// <inheritdoc />
    public void Put<T>(DataCollection<T> dataCollection, T value, long? expectedVersion)
    {
        ArgumentNullException.ThrowIfNull(dataCollection);
        _writes.Add(PluginDataRules.CreatePut(dataCollection, _pluginDataStore.GetSchema(dataCollection), value, expectedVersion));
    }

    /// <inheritdoc />
    public void Delete<T>(DataCollection<T> dataCollection, string key, long? expectedVersion)
    {
        ArgumentNullException.ThrowIfNull(dataCollection);
        _writes.Add(PluginDataRules.CreateDelete(_pluginDataStore.GetSchema(dataCollection), key, expectedVersion));
    }
}
