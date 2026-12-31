using System.IO.Compression;
using EByte.Fily.Contracts.Previews;
using Microsoft.Extensions.Logging;
using NetVips;

namespace EByte.Fily.Plugins.Thumbnails.OpenDocument;

/// <summary>Makes WebP thumbnails of OpenDocument files from the preview their office suite stored in them.</summary>
internal sealed class OpenDocumentThumbnailGenerator : IThumbnailGenerator
{
    /// <summary>Larger files get no thumbnail.</summary>
    public const long MaxFileSize = 512L * 1024 * 1024;

    /// <summary>The stored preview may be no larger: it is read into memory.</summary>
    private const long MaxPreviewSize = 4L * 1024 * 1024;

    private static readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".odt", ".ods", ".odp", ".odg", ".ott", ".ots", ".otp", ".otg",
    };

    private readonly ILogger<OpenDocumentThumbnailGenerator> _logger;

    /// <summary>Initializes a new instance of the <see cref="OpenDocumentThumbnailGenerator"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public OpenDocumentThumbnailGenerator(ILogger<OpenDocumentThumbnailGenerator> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Fily.Thumbnails.OpenDocument";

    /// <inheritdoc />
    public int? GetPriority(string fileName, long size)
    {
        return ThumbnailEncoder.IsAvailable && size <= MaxFileSize && _extensions.Contains(Path.GetExtension(fileName)) ? 0 : null;
    }

    /// <inheritdoc />
    public async Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken)
    {
        await using var copy = await SeekableCopy.CreateAsync(content, cancellationToken);
        try
        {
            await using var zipArchive = await ZipArchive.CreateAsync(copy, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null, cancellationToken);
            var entry = zipArchive.GetEntry("Thumbnails/thumbnail.png");
            if (entry is null || entry.Length > MaxPreviewSize)
            {
                ThumbnailsLog.NotRendered(_logger, fileName);
                return null;
            }

            var preview = new byte[entry.Length];
            await using (var entryStream = await entry.OpenAsync(cancellationToken))
            {
                await entryStream.ReadExactlyAsync(preview, cancellationToken);
            }

            return ThumbnailEncoder.FromEncoded(preview, maxSize);
        }
        catch (Exception ex) when (ex is InvalidDataException or VipsException or EndOfStreamException)
        {
            ThumbnailsLog.NotAnImage(_logger, ex, fileName);
            return null;
        }
    }
}
