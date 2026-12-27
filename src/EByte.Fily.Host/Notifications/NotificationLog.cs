namespace EByte.Fily.Host.Notifications;

/// <summary>Log messages about notifications.</summary>
internal static partial class NotificationLog
{
    /// <summary>Logs that nobody was notified.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="code">The notification's code.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 110, Level = LogLevel.Warning, Message = "Nobody was notified of {Code}.")]
    public static partial void NotifyFailed(ILogger logger, string code, Exception exception);

    /// <summary>Logs that a channel failed; the others still got the notification.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="channelType">The channel's type name.</param>
    /// <param name="code">The notification's code.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 111, Level = LogLevel.Warning, Message = "The notification channel {ChannelType} failed to take {Code}.")]
    public static partial void ChannelFailed(ILogger logger, string channelType, string code, Exception exception);
}
