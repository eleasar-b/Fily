using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Host.Data;

/// <summary>
/// One plug-in's data store: it adds the plug-in's key to every collection, so the plug-in reaches
/// only its own tables, and checks what plug-ins pass before the database plug-in sees it. It holds
/// nothing of the plug-in, which keeps the only reference to it.
/// </summary>
internal sealed class PluginDataStore : IPluginDataStore
{
    private readonly string _pluginKey;
    private readonly Func<IPluginDataProvider> _resolvePluginDataProvider;

    /// <summary>Creates the store.</summary>
    /// <param name="pluginKey">The key of the plug-in that owns the data.</param>
    /// <param name="resolvePluginDataProvider">Finds the database plug-in's provider.</param>
    public PluginDataStore(string pluginKey, Func<IPluginDataProvider> resolvePluginDataProvider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginKey);
        _pluginKey = pluginKey;
        _resolvePluginDataProvider = resolvePluginDataProvider;
    }

    /// <inheritdoc />
    public IPluginDataCollection<T> Collection<T>(DataCollection<T> dataCollection)
    {
        ArgumentNullException.ThrowIfNull(dataCollection);
        return new PluginDataCollection<T>(dataCollection, GetSchema(dataCollection), _resolvePluginDataProvider);
    }

    /// <inheritdoc />
    public async Task ExecuteBatchAsync(Action<IPluginDataBatch> build, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(build);
        var pluginDataBatch = new PluginDataBatch(this);
        build(pluginDataBatch);
        if (pluginDataBatch.Writes.Count > 0)
        {
            await _resolvePluginDataProvider().WriteAsync(pluginDataBatch.Writes, cancellationToken);
        }
    }

    /// <summary>Describes a collection of this plug-in for the database plug-in.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="dataCollection">The collection.</param>
    /// <returns>The collection's schema.</returns>
    public DataCollectionSchema GetSchema<T>(DataCollection<T> dataCollection)
    {
        return new DataCollectionSchema(_pluginKey, dataCollection.Name, [.. dataCollection.Indexes]);
    }
}
