using System.Security.Cryptography;
using System.Text;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Plugins.PostgreSql.PluginData;

/// <summary>The names and column types of a collection's table; every name is safe to put into SQL as is.</summary>
internal sealed class PluginDataTable
{
    private const int MaxIdentifierLength = 63;

    /// <summary>Works out the table of a collection.</summary>
    /// <param name="dataCollectionSchema">The collection.</param>
    public PluginDataTable(DataCollectionSchema dataCollectionSchema)
    {
        Schema = dataCollectionSchema;
        Name = Shorten("fily_data_" + Sanitize(dataCollectionSchema.PluginKey) + "__" + dataCollectionSchema.Name);
    }

    /// <summary>Gets the collection.</summary>
    public DataCollectionSchema Schema { get; }

    /// <summary>Gets the table's name, such as <c>fily_data_ebyte_fily_files__links</c>.</summary>
    public string Name { get; }

    /// <summary>Gets the text that tells two versions of the collection's indexes apart.</summary>
    public string Signature => Name + ":" + string.Join(",", Schema.Indexes.Select(i => $"{i.Name}/{i.Type}/{i.IsUnique}"));

    /// <summary>Finds an index of the collection.</summary>
    /// <param name="indexName">The index's name.</param>
    /// <returns>The index.</returns>
    /// <exception cref="ArgumentException">The collection has no such index.</exception>
    public DataIndexSchema GetIndex(string indexName)
    {
        return Schema.Indexes.FirstOrDefault(i => i.Name == indexName)
            ?? throw new ArgumentException($"The collection '{Schema.Name}' has no index '{indexName}'.", nameof(indexName));
    }

    /// <summary>Gets the column of an index, such as <c>ix_node_id</c> for <c>nodeId</c>.</summary>
    /// <param name="dataIndexSchema">The index.</param>
    /// <returns>The column's name.</returns>
    public static string GetColumn(DataIndexSchema dataIndexSchema)
    {
        var stringBuilder = new StringBuilder("ix_");
        foreach (var c in dataIndexSchema.Name)
        {
            stringBuilder.Append(char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : c.ToString());
        }

        return Shorten(stringBuilder.ToString());
    }

    /// <summary>Gets the name of an index's database index; unique ones are named apart, so changing that replaces it.</summary>
    /// <param name="dataIndexSchema">The index.</param>
    /// <param name="isUnique">Whether the name is for the unique variant.</param>
    /// <returns>The database index's name.</returns>
    public string GetIndexName(DataIndexSchema dataIndexSchema, bool isUnique)
    {
        return Shorten(Name + "_" + GetColumn(dataIndexSchema) + (isUnique ? "_ux" : "_ix"));
    }

    /// <summary>Gets the column type of an index, as <c>information_schema</c> names it.</summary>
    /// <param name="dataFieldType">The index's type.</param>
    /// <returns>The column type.</returns>
    public static string GetColumnType(DataFieldType dataFieldType)
    {
        return dataFieldType switch
        {
            DataFieldType.Text => "text",
            DataFieldType.Uuid => "uuid",
            DataFieldType.Number => "bigint",
            DataFieldType.Boolean => "boolean",
            DataFieldType.Timestamp => "timestamp with time zone",
            _ => throw new ArgumentOutOfRangeException(nameof(dataFieldType), dataFieldType, null),
        };
    }

    /// <summary>Gets the expression that computes an index's column from the item's JSON.</summary>
    /// <param name="dataIndexSchema">The index.</param>
    /// <returns>The SQL expression.</returns>
    public static string GetColumnExpression(DataIndexSchema dataIndexSchema)
    {
        // The name has only letters and digits (checked by DataCollection), so it is safe in a literal.
        var text = $"(body ->> '{dataIndexSchema.Name}')";
        return dataIndexSchema.Type switch
        {
            DataFieldType.Text => text,
            DataFieldType.Uuid => $"({text}::uuid)",
            DataFieldType.Number => $"({text}::bigint)",
            DataFieldType.Boolean => $"({text}::boolean)",
            DataFieldType.Timestamp => $"{PluginDataSchema.TimestampFunction}({text})",
            _ => throw new ArgumentOutOfRangeException(nameof(dataIndexSchema), dataIndexSchema.Type, null),
        };
    }

    private static string Sanitize(string pluginKey)
    {
        return new string([.. pluginKey.ToLowerInvariant().Select(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') ? c : '_')]);
    }

    private static string Shorten(string identifier)
    {
        if (identifier.Length <= MaxIdentifierLength)
        {
            return identifier;
        }

        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identifier)))[..8];
        return identifier[..(MaxIdentifierLength - 9)] + "_" + hash;
    }
}
