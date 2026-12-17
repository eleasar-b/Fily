namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>An indexed top-level JSON property of a collection.</summary>
/// <param name="Name">The JSON property's name, in camel case: letters and digits.</param>
/// <param name="Type">The property's type.</param>
/// <param name="IsUnique">Whether two items may not have the same value; items without a value never conflict.</param>
public sealed record DataIndexSchema(string Name, DataFieldType Type, bool IsUnique);
