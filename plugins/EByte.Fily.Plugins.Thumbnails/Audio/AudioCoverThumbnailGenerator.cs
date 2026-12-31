using ATL;
using EByte.Fily.Contracts.Previews;
using Microsoft.Extensions.Logging;
using NetVips;

namespace EByte.Fily.Plugins.Thumbnails.Audio;

/// <summary>Makes WebP thumbnails of audio files from their embedded cover pictures.</summary>
internal sealed class AudioCoverThumbnailGenerator : IThumbnailGenerator
{
    /// <summary>Larger files get no thumbnail.</summary>
    public const long MaxFileSize = 1024L * 1024 * 1024;

    private static readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".m4a", ".m4b", ".aac", ".flac", ".ogg", ".oga", ".opus", ".wma", ".aif", ".aiff", ".wav", ".ape", ".wv",
    };

    private readonly ILogger<AudioCoverThumbnailGenerator> _logger;

    /// <summary>Initializes a new instance of the <see cref="AudioCoverThumbnailGenerator"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public AudioCoverThumbnailGenerator(ILogger<AudioCoverThumbnailGenerator> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Fily.Thumbnails.AudioCovers";

    /// <inheritdoc />
    public int? GetPriority(string fileName, long size)
    {
        return ThumbnailEncoder.IsAvailable && size <= MaxFileSize && _extensions.Contains(Path.GetExtension(fileName)) ? 0 : null;
    }

    /// <inheritdoc />
    public async Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken)
    {
        await using var copy = await SeekableCopy.CreateAsync(content, cancellationToken);
        return await Task.Run(() => Generate(copy, fileName, maxSize), cancellationToken);
    }

    private GeneratedThumbnail? Generate(Stream content, string fileName, int maxSize)
    {
        try
        {
            // ATL tells the format from the content.
            var track = new Track(content, string.Empty);
            var picture = track.EmbeddedPictures.FirstOrDefault(p => p.PicType == PictureInfo.PIC_TYPE.Front)
                ?? track.EmbeddedPictures.FirstOrDefault();
            if (picture?.PictureData is not { Length: > 0 } pictureData)
            {
                ThumbnailsLog.NotRendered(_logger, fileName);
                return null;
            }

            return ThumbnailEncoder.FromEncoded(pictureData, maxSize);
        }
        catch (VipsException ex)
        {
            ThumbnailsLog.NotAnImage(_logger, ex, fileName);
            return null;
        }
    }
}
