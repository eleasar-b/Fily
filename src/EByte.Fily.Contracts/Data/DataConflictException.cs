namespace EByte.Fily.Contracts.Data;

/// <summary>
/// A write was refused because the stored item's version is not the expected one, or a unique index
/// already has the value; read again and decide.
/// </summary>
public sealed class DataConflictException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What conflicted.</param>
    public DataConflictException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What conflicted.</param>
    /// <param name="innerException">The database's error.</param>
    public DataConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
