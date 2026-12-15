using EByte.Fily.Contracts.Previews;
using Microsoft.Extensions.Logging;
using NetVips;

namespace EByte.Fily.Plugins.Thumbnails;

/// <summary>Makes WebP thumbnails of JPEG, PNG, GIF, WebP, TIFF, AVIF and SVG files with libvips.</summary>
internal sealed class ImageThumbnailGenerator : IThumbnailGenerator
{
    /// <summary>Larger files get no thumbnail.</summary>
    public const long MaxFileSize = 256L * 1024 * 1024;

    private static readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".tif", ".tiff", ".avif", ".svg",
    };

    private readonly ILogger<ImageThumbnailGenerator> _logger;
    private readonly bool _isAvailable;

    /// <summary>Initializes a new instance of the <see cref="ImageThumbnailGenerator"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public ImageThumbnailGenerator(ILogger<ImageThumbnailGenerator> logger)
    {
        _logger = logger;
        _isAvailable = ThumbnailEncoder.IsAvailable;
        if (!_isAvailable)
        {
            // shortcut: libvips ships for linux-x64 and linux-arm64 only; add more native packages if hosts on other platforms need thumbnails.
            ThumbnailsLog.LibvipsMissing(_logger, ModuleInitializer.Exception);
        }
    }

    /// <inheritdoc />
    public string Name => "Fily.Thumbnails.Images";

    /// <inheritdoc />
    public int? GetPriority(string fileName, long size)
    {
        return _isAvailable && size <= MaxFileSize && _extensions.Contains(Path.GetExtension(fileName)) ? 0 : null;
    }

    /// <inheritdoc />
    public Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken)
    {
        // libvips reads the stream synchronously: keep that off the caller's thread.
        return Task.Run(() => Generate(content, fileName, maxSize), cancellationToken);
    }

    private GeneratedThumbnail? Generate(Stream content, string fileName, int maxSize)
    {
        try
        {
            using var image = Image.ThumbnailStream(content, maxSize, height: maxSize, size: Enums.Size.Down);
            return ThumbnailEncoder.Encode(image);
        }
        catch (VipsException ex)
        {
            ThumbnailsLog.NotAnImage(_logger, ex, fileName);
            return null;
        }
    }
}
