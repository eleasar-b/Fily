using System.Diagnostics.CodeAnalysis;
namespace EByte.Fily.Contracts.Data;

/// <summary>One collection of a plug-in's data; see <see cref="IPluginDataStore"/>.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
[SuppressMessage("Naming", "CA1711", Justification = "A collection of stored items, not a .NET collection type; the name was chosen for the contract.")]
public interface IPluginDataCollection<T>
{
    /// <summary>Reads one item.</summary>
    /// <param name="key">The item's key.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The item, or <see langword="null"/> if there is none with that key.</returns>
    Task<StoredItem<T>?> GetAsync(string key, CancellationToken cancellationToken);

    /// <summary>Adds or replaces an item; its key comes from the collection's key selector.</summary>
    /// <param name="value">The item.</param>
    /// <param name="expectedVersion">
    /// <see langword="null"/> to write whatever is stored; <c>0</c> to add the item only if its key is
    /// free; otherwise the version the stored item must still have, as read before.
    /// </param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The stored item with its new version.</returns>
    /// <exception cref="DataConflictException">The stored version is not <paramref name="expectedVersion"/>, or a unique index already has the value.</exception>
    Task<StoredItem<T>> PutAsync(T value, long? expectedVersion, CancellationToken cancellationToken);

    /// <summary>Removes an item.</summary>
    /// <param name="key">The item's key.</param>
    /// <param name="expectedVersion"><see langword="null"/> to remove whatever is stored; otherwise the version the stored item must still have.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="true"/> if an item was removed; <see langword="false"/> if there was none and no version was expected.</returns>
    /// <exception cref="DataConflictException">A version was expected and the item is gone or has another version.</exception>
    Task<bool> DeleteAsync(string key, long? expectedVersion, CancellationToken cancellationToken);

    /// <summary>Starts a query; without conditions it reads every item, ordered by key.</summary>
    /// <returns>The query.</returns>
    IPluginDataQuery<T> Query();
}
