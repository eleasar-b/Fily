namespace EByte.Fily.Host.Identity;

/// <summary>The log messages of the session records.</summary>
internal static partial class SessionLog
{
    /// <summary>Logs a failed run of <see cref="SessionCleanup"/>.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 60, Level = LogLevel.Warning, Message = "Removing expired sessions failed; the next run tries again.")]
    public static partial void CleanupFailed(ILogger logger, Exception exception);

    /// <summary>Logs a session record that could not be removed when its session ended.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 61, Level = LogLevel.Warning, Message = "Removing the record of an ended session failed; the cleanup removes it once it is idle.")]
    public static partial void RemoveFailed(ILogger logger, Exception exception);
}
