namespace EByte.Fily.Contracts.Data;

/// <summary>
/// A query on a collection. It filters and sorts only on the collection's declared indexes, so every
/// database can answer it from an index. Conditions are combined with AND. Results come in pages; pass
/// a page's <see cref="DataPage{T}.NextCursor"/> to <see cref="After"/> for the next one.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
public interface IPluginDataQuery<T>
{
    /// <summary>The most items <see cref="Take"/> allows.</summary>
    const int MaxTake = 1000;

    /// <summary>Keeps the items whose index has the value; <see langword="null"/> keeps those without one.</summary>
    /// <typeparam name="TField">The index's type.</typeparam>
    /// <param name="dataIndex">The index.</param>
    /// <param name="value">The value.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> Where<TField>(DataIndex<T, TField> dataIndex, TField value);

    /// <summary>Keeps the items whose index has one of the values.</summary>
    /// <typeparam name="TField">The index's type.</typeparam>
    /// <param name="dataIndex">The index.</param>
    /// <param name="values">The values; none keeps no item.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> WhereIn<TField>(DataIndex<T, TField> dataIndex, IEnumerable<TField> values);

    /// <summary>Keeps the items whose index is greater than the value.</summary>
    /// <typeparam name="TField">The index's type.</typeparam>
    /// <param name="dataIndex">The index.</param>
    /// <param name="value">The value.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> WhereGreaterThan<TField>(DataIndex<T, TField> dataIndex, TField value);

    /// <summary>Keeps the items whose index is greater than or equal to the value.</summary>
    /// <typeparam name="TField">The index's type.</typeparam>
    /// <param name="dataIndex">The index.</param>
    /// <param name="value">The value.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> WhereGreaterThanOrEqual<TField>(DataIndex<T, TField> dataIndex, TField value);

    /// <summary>Keeps the items whose index is less than the value.</summary>
    /// <typeparam name="TField">The index's type.</typeparam>
    /// <param name="dataIndex">The index.</param>
    /// <param name="value">The value.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> WhereLessThan<TField>(DataIndex<T, TField> dataIndex, TField value);

    /// <summary>Keeps the items whose index is less than or equal to the value.</summary>
    /// <typeparam name="TField">The index's type.</typeparam>
    /// <param name="dataIndex">The index.</param>
    /// <param name="value">The value.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> WhereLessThanOrEqual<TField>(DataIndex<T, TField> dataIndex, TField value);

    /// <summary>Keeps the items whose text index starts with the prefix, compared by ordinal characters.</summary>
    /// <param name="dataIndex">The index.</param>
    /// <param name="prefix">The prefix.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> WhereStartsWith(DataIndex<T, string> dataIndex, string prefix);

    /// <summary>Sorts by an index, ascending, items without a value last; equal values are sorted by key.</summary>
    /// <typeparam name="TField">The index's type.</typeparam>
    /// <param name="dataIndex">The index.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> OrderBy<TField>(DataIndex<T, TField> dataIndex);

    /// <summary>Sorts by an index, descending, items without a value last; equal values are sorted by key.</summary>
    /// <typeparam name="TField">The index's type.</typeparam>
    /// <param name="dataIndex">The index.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> OrderByDescending<TField>(DataIndex<T, TField> dataIndex);

    /// <summary>Sets the page size; the default is 100.</summary>
    /// <param name="count">From 1 to <see cref="MaxTake"/>.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> Take(int count);

    /// <summary>Continues after the page that returned the cursor; the query must be the same as for that page.</summary>
    /// <param name="cursor">A page's <see cref="DataPage{T}.NextCursor"/>, or <see langword="null"/> for the first page.</param>
    /// <returns>This query.</returns>
    IPluginDataQuery<T> After(string? cursor);

    /// <summary>Reads one page.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The page.</returns>
    /// <exception cref="ArgumentException">The cursor is invalid or belongs to another query.</exception>
    Task<DataPage<T>> ToPageAsync(CancellationToken cancellationToken);

    /// <summary>Counts the items that match the conditions; sorting and paging are ignored.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The number of items.</returns>
    Task<long> CountAsync(CancellationToken cancellationToken);
}
