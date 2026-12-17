using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Host.Data;

/// <summary>Builds a query and checks that it uses only the collection's indexes.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
internal sealed class PluginDataQuery<T> : IPluginDataQuery<T>
{
    private const int DefaultTake = 100;

    private readonly DataCollection<T> _dataCollection;
    private readonly DataCollectionSchema _dataCollectionSchema;
    private readonly Func<IPluginDataProvider> _resolvePluginDataProvider;
    private readonly List<DataFilter> _filters = [];
    private string? _orderBy;
    private bool _descending;
    private int _take = DefaultTake;
    private string? _after;

    /// <summary>Starts a query without conditions.</summary>
    /// <param name="dataCollection">The plug-in's declaration.</param>
    /// <param name="dataCollectionSchema">The collection as the database plug-in sees it.</param>
    /// <param name="resolvePluginDataProvider">Finds the database plug-in's provider.</param>
    public PluginDataQuery(DataCollection<T> dataCollection, DataCollectionSchema dataCollectionSchema, Func<IPluginDataProvider> resolvePluginDataProvider)
    {
        _dataCollection = dataCollection;
        _dataCollectionSchema = dataCollectionSchema;
        _resolvePluginDataProvider = resolvePluginDataProvider;
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> Where<TField>(DataIndex<T, TField> dataIndex, TField value)
    {
        return Add(dataIndex, DataFilterOperator.Equal, [Normalize(value)]);
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> WhereIn<TField>(DataIndex<T, TField> dataIndex, IEnumerable<TField> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Add(dataIndex, DataFilterOperator.In, [.. values.Select(v => Normalize(v)).Distinct()]);
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> WhereGreaterThan<TField>(DataIndex<T, TField> dataIndex, TField value)
    {
        return AddRange(dataIndex, DataFilterOperator.GreaterThan, value);
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> WhereGreaterThanOrEqual<TField>(DataIndex<T, TField> dataIndex, TField value)
    {
        return AddRange(dataIndex, DataFilterOperator.GreaterThanOrEqual, value);
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> WhereLessThan<TField>(DataIndex<T, TField> dataIndex, TField value)
    {
        return AddRange(dataIndex, DataFilterOperator.LessThan, value);
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> WhereLessThanOrEqual<TField>(DataIndex<T, TField> dataIndex, TField value)
    {
        return AddRange(dataIndex, DataFilterOperator.LessThanOrEqual, value);
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> WhereStartsWith(DataIndex<T, string> dataIndex, string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        return Add(dataIndex, DataFilterOperator.StartsWith, [prefix]);
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> OrderBy<TField>(DataIndex<T, TField> dataIndex)
    {
        _orderBy = Check(dataIndex).Name;
        _descending = false;
        return this;
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> OrderByDescending<TField>(DataIndex<T, TField> dataIndex)
    {
        _orderBy = Check(dataIndex).Name;
        _descending = true;
        return this;
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> Take(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, IPluginDataQuery<T>.MaxTake);
        _take = count;
        return this;
    }

    /// <inheritdoc />
    public IPluginDataQuery<T> After(string? cursor)
    {
        _after = cursor;
        return this;
    }

    /// <inheritdoc />
    public async Task<DataPage<T>> ToPageAsync(CancellationToken cancellationToken)
    {
        var dataQueryRequest = new DataQueryRequest([.. _filters], _orderBy, _descending, _take, _after);
        var storedDataPage = await _resolvePluginDataProvider().QueryAsync(_dataCollectionSchema, dataQueryRequest, cancellationToken);
        return new DataPage<T>(
            [.. storedDataPage.Items.Select(s => PluginDataCollection<T>.ToItem(_dataCollection, s))],
            storedDataPage.NextCursor);
    }

    /// <inheritdoc />
    public Task<long> CountAsync(CancellationToken cancellationToken)
    {
        return _resolvePluginDataProvider().CountAsync(_dataCollectionSchema, [.. _filters], cancellationToken);
    }

    private static object? Normalize(object? value)
    {
        return value switch
        {
            int number => (long)number,
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToUniversalTime(),
            _ => value,
        };
    }

    private PluginDataQuery<T> AddRange<TField>(DataIndex<T, TField> dataIndex, DataFilterOperator dataFilterOperator, TField value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Add(dataIndex, dataFilterOperator, [Normalize(value)]);
    }

    private PluginDataQuery<T> Add<TField>(DataIndex<T, TField> dataIndex, DataFilterOperator dataFilterOperator, IReadOnlyList<object?> values)
    {
        _filters.Add(new DataFilter(Check(dataIndex).Name, dataFilterOperator, values));
        return this;
    }

    private DataIndexSchema Check<TField>(DataIndex<T, TField> dataIndex)
    {
        ArgumentNullException.ThrowIfNull(dataIndex);
        // An index of another collection of the same type would compile, but its column is not here.
        return _dataCollection.Indexes.Any(i => ReferenceEquals(i, dataIndex.Schema))
            ? dataIndex.Schema
            : throw new ArgumentException($"The index '{dataIndex.Schema.Name}' does not belong to the collection '{_dataCollection.Name}'.", nameof(dataIndex));
    }
}
