namespace EByte.Fily.Host.Messaging;

/// <summary>Log messages about events for browser tabs.</summary>
internal static partial class ClientEventsLog
{
    /// <summary>Logs that an event could not be sent; tabs see the change when they load again.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="eventName">The event's name.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 100, Level = LogLevel.Warning, Message = "The event {EventName} could not be sent to the browser tabs; they see the change when they load again.")]
    public static partial void RaiseFailed(ILogger logger, string eventName, Exception exception);
}
