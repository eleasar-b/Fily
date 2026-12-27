using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Notifications;

/// <summary>Log messages of the notifications plug-in.</summary>
internal static partial class NotificationsLog
{
    /// <summary>Logs that old notifications could not be deleted.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Deleting old notifications failed; the next run tries again.")]
    public static partial void CleanupFailed(ILogger logger, Exception exception);
}
