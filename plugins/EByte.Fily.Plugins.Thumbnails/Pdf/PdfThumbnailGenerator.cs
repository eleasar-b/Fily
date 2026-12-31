using System.Runtime.InteropServices;
using EByte.Fily.Contracts.Previews;
using Microsoft.Extensions.Logging;
using NetVips;

namespace EByte.Fily.Plugins.Thumbnails.Pdf;

/// <summary>Makes WebP thumbnails of a PDF's first page with PDFium.</summary>
internal sealed class PdfThumbnailGenerator : IThumbnailGenerator
{
    /// <summary>Larger files get no thumbnail: each is copied to temporary disk space first.</summary>
    public const long MaxFileSize = 100L * 1024 * 1024;

    private readonly ILogger<PdfThumbnailGenerator> _logger;
    private readonly bool _isAvailable;

    /// <summary>Initializes a new instance of the <see cref="PdfThumbnailGenerator"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public PdfThumbnailGenerator(ILogger<PdfThumbnailGenerator> logger)
    {
        _logger = logger;
        if (!ThumbnailEncoder.IsAvailable)
        {
            return;
        }

        try
        {
            lock (PdfiumNative.Lock)
            {
                PdfiumNative.InitLibrary();
            }

            _isAvailable = true;
        }
        catch (DllNotFoundException ex)
        {
            ThumbnailsLog.PdfiumMissing(_logger, ex);
        }
    }

    /// <inheritdoc />
    public string Name => "Fily.Thumbnails.Pdf";

    /// <inheritdoc />
    public int? GetPriority(string fileName, long size)
    {
        return _isAvailable && size <= MaxFileSize && string.Equals(Path.GetExtension(fileName), ".pdf", StringComparison.OrdinalIgnoreCase) ? 0 : null;
    }

    /// <inheritdoc />
    public async Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken)
    {
        // PDFium reads only the blocks it needs, but in any order: from a copy that can seek, not from memory.
        await using var copy = await SeekableCopy.CreateAsync(content, cancellationToken);
        var pixels = Render(copy, maxSize, out var width, out var height);
        if (pixels is null)
        {
            ThumbnailsLog.NotRendered(_logger, fileName);
            return null;
        }

        using var bgrx = Image.NewFromMemory(pixels, width, height, 4, Enums.BandFormat.Uchar);
        using var rgb = bgrx[2].Bandjoin(bgrx[1], bgrx[0]).Copy(interpretation: Enums.Interpretation.Srgb);
        return ThumbnailEncoder.Encode(rgb);
    }

    private static unsafe byte[]? Render(FileStream file, int maxSize, out int width, out int height)
    {
        width = 0;
        height = 0;
        var fileHandle = GCHandle.Alloc(file);
        try
        {
            // On the stack: it stays where it is until the document is closed below.
            var fileAccess = new PdfiumFileAccess
            {
                FileLength = (nuint)file.Length,
                GetBlock = &GetBlock,
                Parameter = GCHandle.ToIntPtr(fileHandle),
            };
            lock (PdfiumNative.Lock)
            {
                var document = PdfiumNative.LoadCustomDocument(&fileAccess, IntPtr.Zero);
                if (document == IntPtr.Zero)
                {
                    return null;
                }

                try
                {
                    var page = PdfiumNative.LoadPage(document, 0);
                    if (page == IntPtr.Zero)
                    {
                        return null;
                    }

                    try
                    {
                        var pageWidth = PdfiumNative.GetPageWidth(page);
                        var pageHeight = PdfiumNative.GetPageHeight(page);
                        if (pageWidth <= 0 || pageHeight <= 0)
                        {
                            return null;
                        }

                        var scale = maxSize / Math.Max(pageWidth, pageHeight);
                        width = Math.Max(1, (int)Math.Round(pageWidth * scale));
                        height = Math.Max(1, (int)Math.Round(pageHeight * scale));
                        return RenderPage(page, width, height);
                    }
                    finally
                    {
                        PdfiumNative.ClosePage(page);
                    }
                }
                finally
                {
                    PdfiumNative.CloseDocument(document);
                }
            }
        }
        finally
        {
            fileHandle.Free();
        }
    }

    /// <summary>Reads a block for PDFium; an exception must not reach native code, so failures answer 0.</summary>
    [UnmanagedCallersOnly]
    private static unsafe int GetBlock(IntPtr parameter, nuint position, byte* buffer, nuint size)
    {
        try
        {
            var file = (FileStream)GCHandle.FromIntPtr(parameter).Target!;
            file.Position = checked((long)position);
            file.ReadExactly(new Span<byte>(buffer, checked((int)size)));
            return 1;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static byte[]? RenderPage(IntPtr page, int width, int height)
    {
        var bitmap = PdfiumNative.CreateBitmap(width, height, 0);
        if (bitmap == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            PdfiumNative.FillRect(bitmap, 0, 0, width, height, 0xFFFFFFFF);
            PdfiumNative.RenderPage(bitmap, page, 0, 0, width, height, 0, PdfiumNative.RenderAnnotations);
            var buffer = PdfiumNative.GetBuffer(bitmap);
            var stride = PdfiumNative.GetStride(bitmap);
            var pixels = new byte[width * height * 4];
            for (var row = 0; row < height; row++)
            {
                Marshal.Copy(buffer + (row * stride), pixels, row * width * 4, width * 4);
            }

            return pixels;
        }
        finally
        {
            PdfiumNative.DestroyBitmap(bitmap);
        }
    }
}
