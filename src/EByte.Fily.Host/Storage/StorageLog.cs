namespace EByte.Fily.Host.Storage;

/// <summary>Log messages about the trash and orphaned blobs.</summary>
internal static partial class StorageLog
{
    /// <summary>Logs that the cleanup failed.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 20, Level = LogLevel.Warning, Message = "Emptying the trash or deleting orphaned blobs failed; the next run tries again.")]
    public static partial void CleanupFailed(ILogger logger, Exception exception);

    /// <summary>Logs what the cleanup removed.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="nodeCount">The number of folders and files removed from the trash.</param>
    /// <param name="blobCount">The number of blobs deleted.</param>
    [LoggerMessage(EventId = 21, Level = LogLevel.Information, Message = "Removed {NodeCount} expired folders and files from the trash and deleted {BlobCount} orphaned blobs.")]
    public static partial void CleanedUp(ILogger logger, int nodeCount, int blobCount);

    /// <summary>Logs that people could not be warned about their storage.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    [LoggerMessage(EventId = 22, Level = LogLevel.Warning, Message = "Checking whether storage is almost full failed; the next change checks again.")]
    public static partial void WarningFailed(ILogger logger, Exception exception);
}
