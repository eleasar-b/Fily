using EByte.Fily.Contracts.Data.Provider;
using Npgsql;

namespace EByte.Fily.Plugins.PostgreSql.PluginData;

/// <summary>Turns filters and cursors into a <c>where</c> clause with parameters.</summary>
internal sealed class PluginDataSqlBuilder
{
    private readonly PluginDataTable _pluginDataTable;
    private readonly List<string> _conditions = [];

    /// <summary>Starts an empty clause.</summary>
    /// <param name="pluginDataTable">The collection's table.</param>
    public PluginDataSqlBuilder(PluginDataTable pluginDataTable)
    {
        _pluginDataTable = pluginDataTable;
    }

    /// <summary>Gets the parameters the conditions use.</summary>
    public List<NpgsqlParameter> Parameters { get; } = [];

    /// <summary>Gets the clause, or empty text without conditions.</summary>
    public string Where => _conditions.Count == 0 ? string.Empty : " where " + string.Join(" and ", _conditions);

    /// <summary>Adds a filter.</summary>
    /// <param name="dataFilter">The filter.</param>
    /// <exception cref="ArgumentException">The filter names an unknown index or has the wrong number of values.</exception>
    public void AddFilter(DataFilter dataFilter)
    {
        var dataIndexSchema = _pluginDataTable.GetIndex(dataFilter.Index);
        var column = PluginDataTable.GetColumn(dataIndexSchema);
        if (dataFilter.Operator == DataFilterOperator.In)
        {
            var values = dataFilter.Values.Where(v => v is not null).ToList();
            var condition = values.Count == 0 ? "false" : $"{column} = any({Add(ToArray(dataIndexSchema.Type, values))})";
            _conditions.Add(dataFilter.Values.Any(v => v is null) ? $"({condition} or {column} is null)" : condition);
            return;
        }

        if (dataFilter.Values.Count != 1)
        {
            throw new ArgumentException($"The filter {dataFilter.Operator} takes one value.", nameof(dataFilter));
        }

        if (dataFilter.Values[0] is not { } value)
        {
            _conditions.Add(dataFilter.Operator == DataFilterOperator.Equal
                ? $"{column} is null"
                : throw new ArgumentException($"The filter {dataFilter.Operator} needs a value.", nameof(dataFilter)));
            return;
        }

        _conditions.Add(dataFilter.Operator switch
        {
            DataFilterOperator.Equal => $"{column} = {Add(value)}",
            DataFilterOperator.GreaterThan => $"{column} > {Add(value)}",
            DataFilterOperator.GreaterThanOrEqual => $"{column} >= {Add(value)}",
            DataFilterOperator.LessThan => $"{column} < {Add(value)}",
            DataFilterOperator.LessThanOrEqual => $"{column} <= {Add(value)}",
            DataFilterOperator.StartsWith => $"starts_with({column}, {Add(value)})",
            _ => throw new ArgumentOutOfRangeException(nameof(dataFilter), dataFilter.Operator, null),
        });
    }

    /// <summary>Adds the condition that continues after a cursor; values missing sort last, equal ones by key.</summary>
    /// <param name="pluginDataCursor">The cursor.</param>
    /// <param name="orderColumn">The column sorted by, or <see langword="null"/> for the key.</param>
    /// <param name="dataFieldType">The type of the sort column.</param>
    public void AddCursor(PluginDataCursor pluginDataCursor, string? orderColumn, DataFieldType dataFieldType)
    {
        var key = Add(pluginDataCursor.Key);
        if (orderColumn is null)
        {
            _conditions.Add($"key > {key}");
        }
        else if (pluginDataCursor.Value is null)
        {
            _conditions.Add($"({orderColumn} is null and key > {key})");
        }
        else
        {
            var value = Add(PluginDataCursor.ParseValue(dataFieldType, pluginDataCursor.Value));
            var comparison = pluginDataCursor.Descending ? "<" : ">";
            _conditions.Add($"({orderColumn} {comparison} {value} or ({orderColumn} = {value} and key > {key}) or {orderColumn} is null)");
        }
    }

    /// <summary>Adds a parameter.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The parameter's placeholder, such as <c>$1</c>.</returns>
    public string Add(object value)
    {
        Parameters.Add(new NpgsqlParameter { Value = value });
        return "$" + Parameters.Count;
    }

    private static object ToArray(DataFieldType dataFieldType, List<object?> values)
    {
        return dataFieldType switch
        {
            DataFieldType.Text => values.Cast<string>().ToArray(),
            DataFieldType.Uuid => values.Cast<Guid>().ToArray(),
            DataFieldType.Number => values.Cast<long>().ToArray(),
            DataFieldType.Boolean => values.Cast<bool>().ToArray(),
            DataFieldType.Timestamp => values.Cast<DateTimeOffset>().ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(dataFieldType), dataFieldType, null),
        };
    }
}
