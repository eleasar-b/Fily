namespace EByte.Fily.Contracts.Data.Provider;

/// <summary>How a <see cref="DataFilter"/> compares an index with its values.</summary>
public enum DataFilterOperator
{
    /// <summary>Equal to the one value; a <see langword="null"/> value matches items without one.</summary>
    Equal,

    /// <summary>Equal to one of the values; a <see langword="null"/> value matches items without one.</summary>
    In,

    /// <summary>Greater than the one value.</summary>
    GreaterThan,

    /// <summary>Greater than or equal to the one value.</summary>
    GreaterThanOrEqual,

    /// <summary>Less than the one value.</summary>
    LessThan,

    /// <summary>Less than or equal to the one value.</summary>
    LessThanOrEqual,

    /// <summary>Text that starts with the one value, compared by ordinal characters.</summary>
    StartsWith,
}
