namespace EByte.Fily.Host.Uploads;

/// <summary>Log messages about uploads.</summary>
internal static partial class UploadLog
{
    /// <summary>Logs that discarding expired uploads failed.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 10, Level = LogLevel.Warning, Message = "Discarding expired uploads failed; the next run tries again.")]
    public static partial void CleanupFailed(ILogger logger, Exception exception);

    /// <summary>Logs how many expired uploads were discarded.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="uploadCount">The number of uploads.</param>
    [LoggerMessage(EventId = 11, Level = LogLevel.Information, Message = "Discarded {UploadCount} expired uploads.")]
    public static partial void UploadsDiscarded(ILogger logger, int uploadCount);
}
