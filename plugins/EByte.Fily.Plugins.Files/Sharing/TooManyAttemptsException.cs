namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>A share link got too many password attempts in a short time.</summary>
internal sealed class TooManyAttemptsException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Says when to try again.</param>
    public TooManyAttemptsException(string message)
        : base(message)
    {
    }
}
