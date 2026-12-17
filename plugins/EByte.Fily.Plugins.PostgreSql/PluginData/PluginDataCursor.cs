using System.Globalization;
using System.Text;
using System.Text.Json;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Plugins.PostgreSql.PluginData;

/// <summary>Where a page ended: the last item's key and sort value, with the sort it belongs to.</summary>
/// <param name="OrderBy">The index the query sorted by, or <see langword="null"/> for the key.</param>
/// <param name="Descending">Whether the sort was descending.</param>
/// <param name="Key">The last item's key.</param>
/// <param name="Value">The last item's sort value as invariant text, or <see langword="null"/>.</param>
internal sealed record PluginDataCursor(string? OrderBy, bool Descending, string Key, string? Value)
{
    /// <summary>Turns the cursor into opaque text.</summary>
    /// <returns>The text.</returns>
    public string Encode()
    {
        return Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(this));
    }

    /// <summary>Reads a cursor back and checks it belongs to the query.</summary>
    /// <param name="text">The text <see cref="Encode"/> made.</param>
    /// <param name="dataQueryRequest">The query.</param>
    /// <param name="dataFieldType">The type of the sort index; <see cref="DataFieldType.Text"/> for the key.</param>
    /// <returns>The cursor.</returns>
    /// <exception cref="ArgumentException">The text is no cursor of this query.</exception>
    public static PluginDataCursor Decode(string text, DataQueryRequest dataQueryRequest, DataFieldType dataFieldType)
    {
        PluginDataCursor? pluginDataCursor;
        try
        {
            pluginDataCursor = JsonSerializer.Deserialize<PluginDataCursor>(Convert.FromBase64String(text));
            // Clients can change the text, so a value that does not parse is their error, not ours.
            if (pluginDataCursor?.Value is { } value)
            {
                ParseValue(dataFieldType, value);
            }
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            throw new ArgumentException("The cursor is invalid.", nameof(text), ex);
        }

        return pluginDataCursor is not null && pluginDataCursor.OrderBy == dataQueryRequest.OrderBy && pluginDataCursor.Descending == dataQueryRequest.Descending
            ? pluginDataCursor
            : throw new ArgumentException("The cursor belongs to a query with another sort order.", nameof(text));
    }

    /// <summary>Turns a sort value as read from the database into invariant text.</summary>
    /// <param name="value">The value, or <see cref="DBNull"/>.</param>
    /// <returns>The text, or <see langword="null"/>.</returns>
    public static string? FormatValue(object value)
    {
        return value switch
        {
            DBNull => null,
            DateTime dateTime => new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)).ToString("O", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };
    }

    /// <summary>Turns invariant text back into a value of an index's type.</summary>
    /// <param name="dataFieldType">The index's type.</param>
    /// <param name="text">The text.</param>
    /// <returns>The value.</returns>
    public static object ParseValue(DataFieldType dataFieldType, string text)
    {
        return dataFieldType switch
        {
            DataFieldType.Text => text,
            DataFieldType.Uuid => Guid.Parse(text, CultureInfo.InvariantCulture),
            DataFieldType.Number => long.Parse(text, CultureInfo.InvariantCulture),
            DataFieldType.Boolean => bool.Parse(text),
            DataFieldType.Timestamp => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            _ => throw new ArgumentOutOfRangeException(nameof(dataFieldType), dataFieldType, null),
        };
    }
}
