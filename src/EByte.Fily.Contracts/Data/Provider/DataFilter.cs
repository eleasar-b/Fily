namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>A condition on an indexed property.</summary>
/// <param name="Index">The index's name, one of the collection's <see cref="DataCollectionSchema.Indexes"/>.</param>
/// <param name="Operator">How to compare.</param>
/// <param name="Values">
/// The values to compare with, of the type <see cref="DataFieldType"/> names (<see cref="string"/>,
/// <see cref="Guid"/>, <see cref="long"/>, <see cref="bool"/> or <see cref="DateTimeOffset"/> in UTC), or
/// <see langword="null"/>; one value, except for <see cref="DataFilterOperator.In"/>.
/// </param>
public sealed record DataFilter(string Index, DataFilterOperator Operator, IReadOnlyList<object?> Values);
