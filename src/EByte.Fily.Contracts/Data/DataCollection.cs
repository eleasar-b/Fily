using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Contracts.Data;

/// <summary>
/// Declares a collection of a plug-in's data: its name, how an item's key is made, and the JSON
/// properties that are indexed for queries. Keep it in a static field of the plug-in and add every
/// index there, before the collection is used.
/// </summary>
/// <example>
/// <code>
/// internal static class ShareLinkData
/// {
///     public static readonly DataCollection&lt;ShareLink&gt; Links = new("links", link =&gt; link.Token);
///     public static readonly DataIndex&lt;ShareLink, Guid&gt; NodeId = Links.AddIndex&lt;Guid&gt;("nodeId", unique: true);
///     public static readonly DataIndex&lt;ShareLink, Guid&gt; CreatedBy = Links.AddIndex&lt;Guid&gt;("createdBy");
/// }
/// </code>
/// </example>
/// <typeparam name="T">The type of the items; stored as JSON with camel-case property names.</typeparam>
[SuppressMessage("Naming", "CA1711", Justification = "A collection of stored items, not a .NET collection type; the name was chosen for the contract.")]
public sealed class DataCollection<T>
{
    /// <summary>The longest name of a collection or index.</summary>
    public const int MaxNameLength = 40;

    /// <summary>The longest key, in characters.</summary>
    public const int MaxKeyLength = 512;

    private readonly Func<T, string> _keySelector;
    private readonly List<DataIndexSchema> _indexes = [];

    // Owned by the collection, so its cached type information goes away with the plug-in that declared it.
    private readonly JsonSerializerOptions _jsonSerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Declares a collection.</summary>
    /// <param name="name">Unique within the plug-in: lowercase letters, digits and <c>_</c>, starting with a letter, such as <c>links</c>.</param>
    /// <param name="keySelector">Makes an item's key, such as its id as text.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is invalid.</exception>
    public DataCollection(string name, Func<T, string> keySelector)
    {
        ArgumentNullException.ThrowIfNull(keySelector);
        if (!IsValidName(name, allowUpperCase: false, allowUnderscore: true))
        {
            throw new ArgumentException(
                $"The collection name '{name}' is invalid: use 1 to {MaxNameLength} lowercase letters, digits and '_', starting with a letter.", nameof(name));
        }

        Name = name;
        _keySelector = keySelector;
    }

    /// <summary>Gets the collection's name.</summary>
    public string Name { get; }

    /// <summary>Gets the indexed properties.</summary>
    public IReadOnlyList<DataIndexSchema> Indexes => _indexes;

    /// <summary>
    /// Indexes a top-level JSON property of the items, so queries can filter and sort on it. The
    /// database computes the index from the stored JSON, so adding one later also indexes the items
    /// stored before.
    /// </summary>
    /// <typeparam name="TField">
    /// The property's type: <see cref="string"/>, <see cref="Guid"/>, <see cref="int"/>,
    /// <see cref="long"/>, <see cref="bool"/> or <see cref="DateTimeOffset"/>, each also nullable.
    /// A store may compare points in time to whole microseconds only.
    /// </typeparam>
    /// <param name="jsonPropertyName">The property's name in the JSON, in camel case, such as <c>nodeId</c> for <c>NodeId</c>.</param>
    /// <param name="unique">Whether two items may not have the same value; items without a value never conflict.</param>
    /// <returns>The index, to use in queries.</returns>
    /// <exception cref="ArgumentException">The name is invalid or already indexed.</exception>
    /// <exception cref="NotSupportedException"><typeparamref name="TField"/> is not one of the supported types.</exception>
    public DataIndex<T, TField> AddIndex<TField>(string jsonPropertyName, bool unique = false)
    {
        if (!IsValidName(jsonPropertyName, allowUpperCase: true, allowUnderscore: false))
        {
            throw new ArgumentException(
                $"The index name '{jsonPropertyName}' is invalid: use the camel-case JSON property name, 1 to {MaxNameLength} letters and digits, starting with a lowercase letter.",
                nameof(jsonPropertyName));
        }

        if (_indexes.Any(i => string.Equals(i.Name, jsonPropertyName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"The collection '{Name}' already has an index '{jsonPropertyName}'.", nameof(jsonPropertyName));
        }

        var dataIndexSchema = new DataIndexSchema(jsonPropertyName, GetFieldType(typeof(TField)), unique);
        _indexes.Add(dataIndexSchema);
        return new DataIndex<T, TField>(dataIndexSchema);
    }

    /// <summary>Makes an item's key.</summary>
    /// <param name="value">The item.</param>
    /// <returns>The key.</returns>
    public string GetKey(T value)
    {
        return _keySelector(value);
    }

    /// <summary>Turns an item into the JSON that is stored.</summary>
    /// <param name="value">The item.</param>
    /// <returns>The JSON.</returns>
    public string Serialize(T value)
    {
        return JsonSerializer.Serialize(value, _jsonSerializerOptions);
    }

    /// <summary>Turns stored JSON back into an item.</summary>
    /// <param name="json">The JSON.</param>
    /// <returns>The item.</returns>
    public T Deserialize(string json)
    {
        return JsonSerializer.Deserialize<T>(json, _jsonSerializerOptions)!;
    }

    private static DataFieldType GetFieldType(Type type)
    {
        var underlyingType = Nullable.GetUnderlyingType(type) ?? type;
        if (underlyingType == typeof(string))
        {
            return DataFieldType.Text;
        }

        if (underlyingType == typeof(Guid))
        {
            return DataFieldType.Uuid;
        }

        if (underlyingType == typeof(int) || underlyingType == typeof(long))
        {
            return DataFieldType.Number;
        }

        if (underlyingType == typeof(bool))
        {
            return DataFieldType.Boolean;
        }

        return underlyingType == typeof(DateTimeOffset)
            ? DataFieldType.Timestamp
            : throw new NotSupportedException(
                $"An index of type {type.Name} is not supported; use string, Guid, int, long, bool or DateTimeOffset.");
    }

    private static bool IsValidName(string name, bool allowUpperCase, bool allowUnderscore)
    {
        return !string.IsNullOrEmpty(name)
            && name.Length <= MaxNameLength
            && name[0] is >= 'a' and <= 'z'
            && name.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9')
                || (allowUpperCase && c is >= 'A' and <= 'Z')
                || (allowUnderscore && c == '_'));
    }
}
