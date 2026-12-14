using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.PostgreSql.Messaging;

/// <summary>Log messages of <see cref="PostgreSqlEventBus"/>.</summary>
internal static partial class EventBusLog
{
    /// <summary>Logs that the listening connection is up.</summary>
    /// <param name="logger">The logger.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Event bus connected to PostgreSQL.")]
    public static partial void Connected(ILogger logger);

    /// <summary>Logs that the listening connection broke or could not be opened.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="retryDelay">The time until the next attempt.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Event bus has no connection to PostgreSQL; events for this pod may be lost. Trying again in {RetryDelay}.")]
    public static partial void Disconnected(ILogger logger, TimeSpan retryDelay, Exception exception);

    /// <summary>Logs that a subscriber's handler failed.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="topic">The topic, or <see langword="null"/> for the connected signal.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "An event handler for {Topic} failed.")]
    public static partial void HandlerFailed(ILogger logger, string? topic, Exception exception);

    /// <summary>Logs a notification on the bus's channel that is not an event.</summary>
    /// <param name="logger">The logger.</param>
    [LoggerMessage(EventId = 4, Level = LogLevel.Warning, Message = "Ignored a notification on the event bus channel that is not an event.")]
    public static partial void MalformedNotification(ILogger logger);
}
