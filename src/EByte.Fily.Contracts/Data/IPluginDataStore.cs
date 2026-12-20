using EByte.Fily.Contracts.Roles;

namespace EByte.Fily.Contracts.Data;

/// <summary>
/// A plug-in's own data, kept by the database plug-in on any database Fily supports. A plug-in
/// declares its collections with <see cref="DataCollection{T}"/> and sees only its own. Inject it into the plug-in's services.
/// </summary>
/// <remarks>
/// Items are stored as JSON. Queries filter and sort only on the indexes a collection declares; there
/// are no joins. A plug-in migrates the shape of its items itself, for example with a version field
/// that it upgrades when it reads an item.
/// </remarks>
[FilyRole("Fily.PluginData", "Plug-in data", RoleCardinality.ExactlyOne, Description = "Keeps the data of each plug-in apart from the others.")]
[ProvidedByHost]
public interface IPluginDataStore
{
    /// <summary>Gets a collection of the plug-in; its table and indexes are created on first use.</summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="dataCollection">The collection's declaration.</param>
    /// <returns>The collection.</returns>
    IPluginDataCollection<T> Collection<T>(DataCollection<T> dataCollection);

    /// <summary>
    /// Writes to one or more of the plug-in's collections in one transaction: either every write
    /// happens or none does.
    /// </summary>
    /// <param name="build">Adds the writes to the batch.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that completes when the batch is written.</returns>
    /// <exception cref="DataConflictException">An expected version did not match, or a unique index already has the value; nothing was written.</exception>
    Task ExecuteBatchAsync(Action<IPluginDataBatch> build, CancellationToken cancellationToken);
}
