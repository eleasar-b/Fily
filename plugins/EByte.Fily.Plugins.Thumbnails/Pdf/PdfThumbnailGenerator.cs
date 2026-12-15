using System.Runtime.InteropServices;
using EByte.Fily.Contracts.Previews;
using Microsoft.Extensions.Logging;
using NetVips;

namespace EByte.Fily.Plugins.Thumbnails.Pdf;

/// <summary>Makes WebP thumbnails of a PDF's first page with PDFium.</summary>
internal sealed class PdfThumbnailGenerator : IThumbnailGenerator
{
    /// <summary>Larger files get no thumbnail: PDFium needs the whole file in memory.</summary>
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
        using var memoryStream = new MemoryStream();
        await content.CopyToAsync(memoryStream, cancellationToken);
        var pixels = Render(memoryStream.GetBuffer(), (int)memoryStream.Length, maxSize, out var width, out var height);
        if (pixels is null)
        {
            ThumbnailsLog.NotRendered(_logger, fileName);
            return null;
        }

        using var bgrx = Image.NewFromMemory(pixels, width, height, 4, Enums.BandFormat.Uchar);
        using var rgb = bgrx[2].Bandjoin(bgrx[1], bgrx[0]).Copy(interpretation: Enums.Interpretation.Srgb);
        return ThumbnailEncoder.Encode(rgb);
    }

    private static byte[]? Render(byte[] file, int length, int maxSize, out int width, out int height)
    {
        width = 0;
        height = 0;
        var fileHandle = GCHandle.Alloc(file, GCHandleType.Pinned);
        try
        {
            lock (PdfiumNative.Lock)
            {
                var document = PdfiumNative.LoadMemDocument(fileHandle.AddrOfPinnedObject(), length, IntPtr.Zero);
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
