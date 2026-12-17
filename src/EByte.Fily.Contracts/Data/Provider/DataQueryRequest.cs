namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>A query on one collection, checked against its indexes before it reaches the database plug-in.</summary>
/// <param name="Filters">The conditions, all of which must hold.</param>
/// <param name="OrderBy">The index to sort by, values missing last and equal values by key; <see langword="null"/> sorts by key.</param>
/// <param name="Descending">Whether <paramref name="OrderBy"/> sorts from the largest value.</param>
/// <param name="Take">The page size, at least 1.</param>
/// <param name="After">The cursor of the page before, as the database plug-in returned it; <see langword="null"/> for the first page.</param>
public sealed record DataQueryRequest(IReadOnlyList<DataFilter> Filters, string? OrderBy, bool Descending, int Take, string? After);
