namespace EByte.Fily.Plugins.Files;

/// <summary>A folder or file does not exist, or is not of the expected kind.</summary>
internal sealed class NodeNotFoundException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Says which node is missing.</param>
    public NodeNotFoundException(string message)
        : base(message)
    {
    }
}
