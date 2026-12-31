namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>A plug-in's collection as a database plug-in sees it; it keeps each in a table of its own.</summary>
/// <param name="PluginKey">The key of the plug-in that owns the collection, such as <c>EByte.Fily.Files</c>.</param>
/// <param name="Name">The collection's name, unique within the plug-in: lowercase letters, digits and <c>_</c>.</param>
/// <param name="Indexes">The indexed properties.</param>
public sealed record DataCollectionSchema(string PluginKey, string Name, IReadOnlyList<DataIndexSchema> Indexes);
