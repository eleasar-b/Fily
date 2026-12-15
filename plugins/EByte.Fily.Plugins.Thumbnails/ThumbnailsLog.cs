using Microsoft.Extensions.Logging;

namespace EByte.Fily.Plugins.Thumbnails;

/// <summary>Log messages of the thumbnails plug-in.</summary>
internal static partial class ThumbnailsLog
{
    /// <summary>Logs that libvips is missing, so the plug-in makes no thumbnails.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">Why libvips could not be loaded.</param>
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "libvips could not be loaded; this plug-in makes no thumbnails.")]
    public static partial void LibvipsMissing(ILogger logger, Exception? exception);

    /// <summary>Logs that a file's content is no image libvips can read.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">The decoder's error.</param>
    /// <param name="fileName">The file's name.</param>
    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "{FileName} is no image libvips can read; it gets no thumbnail.")]
    public static partial void NotAnImage(ILogger logger, Exception exception, string fileName);

    /// <summary>Logs that PDFium is missing, so PDF files get no thumbnails.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="exception">Why PDFium could not be loaded.</param>
    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "PDFium could not be loaded; PDF files get no thumbnails.")]
    public static partial void PdfiumMissing(ILogger logger, Exception exception);

    /// <summary>Logs that a file could not be rendered, for example a damaged or password-protected PDF.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="fileName">The file's name.</param>
    [LoggerMessage(EventId = 4, Level = LogLevel.Information, Message = "{FileName} could not be rendered; it gets no thumbnail.")]
    public static partial void NotRendered(ILogger logger, string fileName);
}
