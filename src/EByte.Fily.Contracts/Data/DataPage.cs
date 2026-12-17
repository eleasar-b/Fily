namespace EByte.Fily.Contracts.Data;

/// <summary>One page of a query's results.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <param name="Items">The items, in the query's order.</param>
/// <param name="NextCursor">Passed to <see cref="IPluginDataQuery{T}.After"/>, reads the next page; <see langword="null"/> on the last page.</param>
public sealed record DataPage<T>(IReadOnlyList<StoredItem<T>> Items, string? NextCursor);
