namespace EByte.Fily.Plugins.Files.Sharing;

/// <summary>A share link needs its password, or the password given was wrong.</summary>
internal sealed class ShareLinkLockedException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">Says what the visitor must do.</param>
    public ShareLinkLockedException(string message)
        : base(message)
    {
    }
}
