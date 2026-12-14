namespace EByte.Fily.Plugins.Files.Access;

/// <summary>A person may see a node but not do what they asked with it.</summary>
internal sealed class AccessDeniedException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Says what the person may not do.</param>
    public AccessDeniedException(string message)
        : base(message)
    {
    }
}
