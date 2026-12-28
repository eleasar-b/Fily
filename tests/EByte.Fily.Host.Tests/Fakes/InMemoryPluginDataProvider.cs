using System.Globalization;
using System.Text.Json.Nodes;
using EByte.Fily.Contracts.Data;
using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>Keeps every plug-in's own data in memory, in place of the PostgreSQL plug-in; the cursor is an offset.</summary>
internal sealed class InMemoryPluginDataProvider : IPluginDataProvider
{
    private readonly Lock _lock = new();
    private readonly Dictionary<(string PluginKey, string Name), SortedDictionary<string, StoredData>> _collections = [];

    /// <inheritdoc />
    public Task<StoredData?> GetAsync(DataCollectionSchema collection, string key, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult(Items(collection).GetValueOrDefault(key));
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<long>> WriteAsync(IReadOnlyList<DataWrite> writes, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            // Writes go to copies first, so a conflict keeps none of them.
            var copies = writes.Select(w => (w.Collection.PluginKey, w.Collection.Name)).Distinct()
                .ToDictionary(k => k, k => new SortedDictionary<string, StoredData>(_collections.GetValueOrDefault(k) ?? [], StringComparer.Ordinal));
            var versions = new List<long>();
            foreach (var dataWrite in writes)
            {
                var items = copies[(dataWrite.Collection.PluginKey, dataWrite.Collection.Name)];
                var stored = items.GetValueOrDefault(dataWrite.Key);
                if (dataWrite.ExpectedVersion is { } expectedVersion && (stored?.Version ?? 0) != expectedVersion)
                {
                    throw new DataConflictException($"The item '{dataWrite.Key}' is not at version {expectedVersion}.");
                }

                if (dataWrite.Json is null)
                {
                    items.Remove(dataWrite.Key);
                    versions.Add(stored?.Version ?? 0);
                    continue;
                }

                var storedData = new StoredData(dataWrite.Key, (stored?.Version ?? 0) + 1, dataWrite.Json);
                var body = JsonNode.Parse(storedData.Json);
                foreach (var dataIndexSchema in dataWrite.Collection.Indexes.Where(i => i.IsUnique))
                {
                    var value = Read(body, dataIndexSchema);
                    if (value is not null && items.Values.Any(s => s.Key != dataWrite.Key && Equals(Read(JsonNode.Parse(s.Json), dataIndexSchema), value)))
                    {
                        throw new DataConflictException("Another item already has this value in a unique index.");
                    }
                }

                items[dataWrite.Key] = storedData;
                versions.Add(storedData.Version);
            }

            foreach (var (key, items) in copies)
            {
                _collections[key] = items;
            }

            return Task.FromResult<IReadOnlyList<long>>(versions);
        }
    }

    /// <inheritdoc />
    public Task<StoredDataPage> QueryAsync(DataCollectionSchema collection, DataQueryRequest dataQueryRequest, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            IEnumerable<StoredData> matches = Match(collection, dataQueryRequest.Filters);
            if (dataQueryRequest.OrderBy is not null)
            {
                var dataIndexSchema = collection.Indexes.Single(i => i.Name == dataQueryRequest.OrderBy);
                var withValue = matches.Where(s => Read(JsonNode.Parse(s.Json), dataIndexSchema) is not null);
                withValue = dataQueryRequest.Descending
                    ? withValue.OrderByDescending(s => Read(JsonNode.Parse(s.Json), dataIndexSchema), Comparer<object?>.Create(Compare))
                    : withValue.OrderBy(s => Read(JsonNode.Parse(s.Json), dataIndexSchema), Comparer<object?>.Create(Compare));
                matches = withValue.Concat(matches.Where(s => Read(JsonNode.Parse(s.Json), dataIndexSchema) is null));
            }

            var offset = 0;
            if (dataQueryRequest.After is not null && !int.TryParse(dataQueryRequest.After, CultureInfo.InvariantCulture, out offset))
            {
                throw new ArgumentException("The cursor is invalid.", nameof(dataQueryRequest));
            }

            var page = matches.Skip(offset).Take(dataQueryRequest.Take + 1).ToList();
            var hasMore = page.Count > dataQueryRequest.Take;
            return Task.FromResult(new StoredDataPage(
                [.. page.Take(dataQueryRequest.Take)],
                hasMore ? (offset + dataQueryRequest.Take).ToString(CultureInfo.InvariantCulture) : null));
        }
    }

    /// <inheritdoc />
    public Task<long> CountAsync(DataCollectionSchema collection, IReadOnlyList<DataFilter> filters, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult((long)Match(collection, filters).Count);
        }
    }

    private static object? Read(JsonNode? body, DataIndexSchema dataIndexSchema)
    {
        var text = body?[dataIndexSchema.Name]?.ToString();
        return text is null ? null : dataIndexSchema.Type switch
        {
            DataFieldType.Uuid => Guid.Parse(text, CultureInfo.InvariantCulture),
            DataFieldType.Number => long.Parse(text, CultureInfo.InvariantCulture),
            DataFieldType.Boolean => bool.Parse(text),
            DataFieldType.Timestamp => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture).ToUniversalTime(),
            _ => text,
        };
    }

    private static int Compare(object? left, object? right)
    {
        return left is string leftText ? string.CompareOrdinal(leftText, (string?)right) : Comparer<object?>.Default.Compare(left, right);
    }

    private static bool Matches(object? value, DataFilter dataFilter)
    {
        var expected = dataFilter.Values.Count > 0 ? dataFilter.Values[0] : null;
        return dataFilter.Operator switch
        {
            DataFilterOperator.Equal => Equals(value, expected),
            DataFilterOperator.In => dataFilter.Values.Any(v => Equals(v, value)),
            DataFilterOperator.StartsWith => value is string text && text.StartsWith((string)expected!, StringComparison.Ordinal),
            _ when value is null => false,
            DataFilterOperator.GreaterThan => Compare(value, expected) > 0,
            DataFilterOperator.GreaterThanOrEqual => Compare(value, expected) >= 0,
            DataFilterOperator.LessThan => Compare(value, expected) < 0,
            _ => Compare(value, expected) <= 0,
        };
    }

    private List<StoredData> Match(DataCollectionSchema collection, IReadOnlyList<DataFilter> filters)
    {
        return Items(collection).Values
            .Where(s => filters.All(f => Matches(Read(JsonNode.Parse(s.Json), collection.Indexes.Single(i => i.Name == f.Index)), f)))
            .ToList();
    }

    private SortedDictionary<string, StoredData> Items(DataCollectionSchema collection)
    {
        if (!_collections.TryGetValue((collection.PluginKey, collection.Name), out var items))
        {
            items = new SortedDictionary<string, StoredData>(StringComparer.Ordinal);
            _collections[(collection.PluginKey, collection.Name)] = items;
        }

        return items;
    }
}
