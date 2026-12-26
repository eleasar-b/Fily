namespace EByte.Fily.Host.Problems;

/// <summary>Log messages about failed requests.</summary>
internal static partial class ProblemLog
{
    /// <summary>Logs which trace id the client got for an unexpected error; the exception itself is logged right before.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="method">The request's method.</param>
    /// <param name="path">The request's path.</param>
    /// <param name="traceId">The trace id in the response.</param>
    [LoggerMessage(EventId = 90, Level = LogLevel.Error, Message = "{Method} {Path} failed unexpectedly; the client got the trace id {TraceId}.")]
    public static partial void RequestFailed(ILogger logger, string method, string path, string traceId);
}
