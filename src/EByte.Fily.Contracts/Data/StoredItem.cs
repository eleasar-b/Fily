namespace EByte.Fily.Contracts.Data;

/// <summary>An item as stored.</summary>
/// <typeparam name="T">The type of the item.</typeparam>
/// <param name="Key">The item's key.</param>
/// <param name="Version">Starts at 1 and grows by one with every write; pass it as the expected version to write only if nobody else has.</param>
/// <param name="Value">The item.</param>
public sealed record StoredItem<T>(string Key, long Version, T Value);
