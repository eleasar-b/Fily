namespace EByte.Fily.Host.Problems;

/// <summary>Log messages about failed requests.</summary>
internal static partial class ProblemLog
{
    /// <summary>Logs an unexpected error with the trace id the client got. Not the path: a share link's path holds its secret token.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="traceId">The trace id in the response.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 90, Level = LogLevel.Error, Message = "A request failed unexpectedly; the client got the trace id {TraceId}.")]
    public static partial void RequestFailed(ILogger logger, string traceId, Exception exception);

    /// <summary>Logs that the API documentation lacks codes of an action.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="action">The action's name.</param>
    /// <param name="codes">The missing codes.</param>
    [LoggerMessage(EventId = 91, Level = LogLevel.Warning, Message = "{Action} answered with {Codes}, which it does not declare. Add it to the action's [ProducesProblems] attribute.")]
    public static partial void CodeNotDeclared(ILogger logger, string action, string codes);
}
