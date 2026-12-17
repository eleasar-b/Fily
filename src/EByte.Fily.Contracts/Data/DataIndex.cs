using EByte.Fily.Contracts.Data.Provider;

namespace EByte.Fily.Contracts.Data;

/// <summary>An indexed property of a collection, made by <see cref="DataCollection{T}.AddIndex{TField}"/>; queries use it.</summary>
/// <typeparam name="T">The type of the collection's items.</typeparam>
/// <typeparam name="TField">The property's type.</typeparam>
public sealed class DataIndex<T, TField>
{
    internal DataIndex(DataIndexSchema dataIndexSchema)
    {
        Schema = dataIndexSchema;
    }

    /// <summary>Gets the index as database plug-ins see it.</summary>
    public DataIndexSchema Schema { get; }
}
