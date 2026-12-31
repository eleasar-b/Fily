using System.Text;
using EByte.Fily.Contracts.Previews;
using Microsoft.Extensions.Logging;
using NetVips;

namespace EByte.Fily.Plugins.Thumbnails.Text;

/// <summary>Makes WebP thumbnails of text and source files: their first lines on a small page.</summary>
internal sealed class TextThumbnailGenerator : IThumbnailGenerator
{
    private const int MaxBytes = 4096;
    private const int MaxLines = 20;
    private const int MaxColumns = 40;

    private static readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".log", ".csv", ".tsv", ".json", ".xml", ".yaml", ".yml", ".toml", ".ini", ".cfg", ".conf", ".env",
        ".html", ".htm", ".css", ".scss", ".js", ".mjs", ".ts", ".tsx", ".jsx", ".vue", ".cs", ".csproj", ".fs", ".vb",
        ".java", ".kt", ".go", ".rs", ".py", ".rb", ".php", ".pl", ".lua", ".c", ".h", ".cpp", ".hpp", ".swift", ".dart",
        ".sh", ".bash", ".ps1", ".bat", ".sql", ".graphql", ".proto", ".tex", ".diff", ".patch",
    };

    private readonly ILogger<TextThumbnailGenerator> _logger;
    private readonly string _fontFile;
    private readonly bool _isAvailable;

    /// <summary>Initializes a new instance of the <see cref="TextThumbnailGenerator"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public TextThumbnailGenerator(ILogger<TextThumbnailGenerator> logger)
    {
        _logger = logger;
        // A bundled font: the image has no fonts, and thumbnails should look the same everywhere.
        _fontFile = Path.Combine(Path.GetDirectoryName(typeof(TextThumbnailGenerator).Assembly.Location) ?? "", "Text", "Fonts", "JetBrainsMonoNL-Regular.ttf");
        _isAvailable = ThumbnailEncoder.IsAvailable && File.Exists(_fontFile);
    }

    /// <inheritdoc />
    public string Name => "Fily.Thumbnails.Text";

    /// <inheritdoc />
    public int? GetPriority(string fileName, long size)
    {
        return _isAvailable && size > 0 && _extensions.Contains(Path.GetExtension(fileName)) ? 0 : null;
    }

    /// <inheritdoc />
    public async Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxBytes];
        var length = await content.ReadAtLeastAsync(buffer, MaxBytes, throwOnEndOfStream: false, cancellationToken);
        var markup = ToMarkup(buffer.AsSpan(0, length));
        if (markup is null)
        {
            ThumbnailsLog.NotRendered(_logger, fileName);
            return null;
        }

        var pageWidth = maxSize * 3 / 4;
        var padding = maxSize / 20;
        using var mask = Image.Text(markup, font: "JetBrains Mono NL 7", fontfile: _fontFile, dpi: 72 * maxSize / 256);
        using var visible = mask.Crop(0, 0, Math.Min(mask.Width, pageWidth - (2 * padding)), Math.Min(mask.Height, maxSize - (2 * padding)));
        // Dark grey ink on white.
        using var ink = (255 - (visible * 0.8)).Cast(Enums.BandFormat.Uchar);
        using var page = ink.Embed(padding, padding, pageWidth, maxSize, extend: Enums.Extend.Background, background: [255]);
        return ThumbnailEncoder.Encode(page);
    }

    /// <summary>Turns a file's first bytes into Pango markup of its first lines, or null when they are no text.</summary>
    /// <param name="bytes">The first bytes.</param>
    /// <returns>The markup, or null.</returns>
    internal static string? ToMarkup(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Contains((byte)0))
        {
            return null;
        }

        var builder = new StringBuilder();
        var lines = Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (var line in lines.Take(MaxLines))
        {
            var columns = 0;
            foreach (var character in line.Replace("\t", "    ", StringComparison.Ordinal))
            {
                if (columns++ == MaxColumns)
                {
                    break;
                }

                builder.Append(character switch
                {
                    '&' => "&amp;",
                    '<' => "&lt;",
                    '>' => "&gt;",
                    _ when char.IsControl(character) => " ",
                    _ => character.ToString(),
                });
            }

            builder.Append('\n');
        }

        var markup = builder.ToString().TrimEnd();
        return markup.Length == 0 ? null : markup;
    }
}
