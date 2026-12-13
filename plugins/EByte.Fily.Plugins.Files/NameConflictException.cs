namespace EByte.Fily.Plugins.Files;

/// <summary>A folder already holds a node with the requested name.</summary>
internal sealed class NameConflictException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Says which name is taken.</param>
    public NameConflictException(string message)
        : base(message)
    {
    }
}
