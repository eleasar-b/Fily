using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Files.Previews;

/// <summary>Log messages of the thumbnails.</summary>
internal static partial class ThumbnailLog
{
    /// <summary>Logs that a thumbnail made after an upload failed; it is made again on request.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="blobId">The id of the file's blob.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Could not make the thumbnail of blob {BlobId}.")]
    public static partial void ThumbnailFailed(ILogger logger, Exception exception, string? blobId);

    /// <summary>Logs that a generator failed; the next one is asked.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">What went wrong.</param>
    /// <param name="generator">The generator's name.</param>
    /// <param name="blobId">The id of the file's blob.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Thumbnail generator {Generator} failed for blob {BlobId}.")]
    public static partial void GeneratorFailed(ILogger logger, Exception exception, string generator, string blobId);
}
