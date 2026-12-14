namespace EByte.Fily.Plugins.Files;

/// <summary>Folders or files do not fit into their owner's quota.</summary>
internal sealed class QuotaExceededException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Says what does not fit.</param>
    public QuotaExceededException(string message)
        : base(message)
    {
    }
}
