namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>An item as a database plug-in stores it.</summary>
/// <param name="Key">The item's key.</param>
/// <param name="Version">The item's version: 1 when added, one more with every write.</param>
/// <param name="Json">The item as JSON.</param>
public sealed record StoredData(string Key, long Version, string Json);
