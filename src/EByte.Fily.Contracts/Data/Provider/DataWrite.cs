namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>One write of a batch.</summary>
/// <param name="Collection">The collection.</param>
/// <param name="Key">The item's key.</param>
/// <param name="Json">The item as JSON; <see langword="null"/> removes the item.</param>
/// <param name="ExpectedVersion">
/// <see langword="null"/> to write whatever is stored; <c>0</c> (adding only) for a key that must be
/// free; otherwise the version the stored item must have.
/// </param>
public sealed record DataWrite(DataCollectionSchema Collection, string Key, string? Json, long? ExpectedVersion);
