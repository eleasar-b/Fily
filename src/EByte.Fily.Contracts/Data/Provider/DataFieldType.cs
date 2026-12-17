namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>The type of an indexed property; each database plug-in maps it to a column type.</summary>
public enum DataFieldType
{
    /// <summary>Text, compared by ordinal characters; a <see cref="string"/> in filters.</summary>
    Text,

    /// <summary>A <see cref="System.Guid"/>.</summary>
    Uuid,

    /// <summary>A 64-bit integer; a <see cref="long"/> in filters.</summary>
    Number,

    /// <summary>A <see cref="bool"/>.</summary>
    Boolean,

    /// <summary>A point in time; a <see cref="System.DateTimeOffset"/> in UTC in filters.</summary>
    Timestamp,
}
