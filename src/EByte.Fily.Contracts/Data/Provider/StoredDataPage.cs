namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>One page of a query's results, as a database plug-in returns it.</summary>
/// <param name="Items">The items, in the query's order.</param>
/// <param name="NextCursor">Text the database plug-in reads back to continue after this page; <see langword="null"/> on the last page.</param>
public sealed record StoredDataPage(IReadOnlyList<StoredData> Items, string? NextCursor);
