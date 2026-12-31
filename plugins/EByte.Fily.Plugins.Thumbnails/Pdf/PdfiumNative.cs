using System.Runtime.InteropServices;

namespace EByte.Fily.Plugins.Thumbnails.Pdf;

/// <summary>The few PDFium functions needed to render a page. PDFium is not thread-safe: callers hold <see cref="Lock"/>.</summary>
internal static class PdfiumNative
{
    /// <summary>Renders annotations such as form field values too.</summary>
    public const int RenderAnnotations = 0x01;

    private const string Library = "pdfium";

    /// <summary>Gets the lock every PDFium call is made under.</summary>
    public static Lock Lock { get; } = new();

    /// <summary>Initializes PDFium; later calls do nothing.</summary>
    [DllImport(Library, EntryPoint = "FPDF_InitLibrary")]
    public static extern void InitLibrary();

    /// <summary>Opens a document that PDFium reads through a callback, block by block, as it needs them.</summary>
    /// <param name="fileAccess">A <see cref="PdfiumFileAccess"/> in native memory that stays valid until the document is closed.</param>
    /// <param name="password">Zero: password-protected files are not opened.</param>
    /// <returns>The document, or zero.</returns>
    [DllImport(Library, EntryPoint = "FPDF_LoadCustomDocument")]
    public static extern IntPtr LoadCustomDocument(IntPtr fileAccess, IntPtr password);

    /// <summary>Closes a document.</summary>
    /// <param name="document">The document.</param>
    [DllImport(Library, EntryPoint = "FPDF_CloseDocument")]
    public static extern void CloseDocument(IntPtr document);

    /// <summary>Loads a page.</summary>
    /// <param name="document">The document.</param>
    /// <param name="index">The page's zero-based index.</param>
    /// <returns>The page, or zero.</returns>
    [DllImport(Library, EntryPoint = "FPDF_LoadPage")]
    public static extern IntPtr LoadPage(IntPtr document, int index);

    /// <summary>Closes a page.</summary>
    /// <param name="page">The page.</param>
    [DllImport(Library, EntryPoint = "FPDF_ClosePage")]
    public static extern void ClosePage(IntPtr page);

    /// <summary>Gets a page's width in points.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The width.</returns>
    [DllImport(Library, EntryPoint = "FPDF_GetPageWidthF")]
    public static extern float GetPageWidth(IntPtr page);

    /// <summary>Gets a page's height in points.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The height.</returns>
    [DllImport(Library, EntryPoint = "FPDF_GetPageHeightF")]
    public static extern float GetPageHeight(IntPtr page);

    /// <summary>Creates a bitmap of four bytes per pixel, BGRx or BGRA.</summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="alpha">1 for an alpha channel.</param>
    /// <returns>The bitmap, or zero.</returns>
    [DllImport(Library, EntryPoint = "FPDFBitmap_Create")]
    public static extern IntPtr CreateBitmap(int width, int height, int alpha);

    /// <summary>Fills a rectangle of a bitmap.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="left">The left edge.</param>
    /// <param name="top">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="color">The color as 0xAARRGGBB.</param>
    [DllImport(Library, EntryPoint = "FPDFBitmap_FillRect")]
    public static extern void FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);

    /// <summary>Renders a page into a bitmap.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="page">The page.</param>
    /// <param name="left">The left edge.</param>
    /// <param name="top">The top edge.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="rotate">The rotation in quarter turns.</param>
    /// <param name="flags">Render flags.</param>
    [DllImport(Library, EntryPoint = "FPDF_RenderPageBitmap")]
    public static extern void RenderPage(IntPtr bitmap, IntPtr page, int left, int top, int width, int height, int rotate, int flags);

    /// <summary>Gets a bitmap's pixels.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <returns>The first byte.</returns>
    [DllImport(Library, EntryPoint = "FPDFBitmap_GetBuffer")]
    public static extern IntPtr GetBuffer(IntPtr bitmap);

    /// <summary>Gets how many bytes a bitmap's row takes.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <returns>The stride.</returns>
    [DllImport(Library, EntryPoint = "FPDFBitmap_GetStride")]
    public static extern int GetStride(IntPtr bitmap);

    /// <summary>Destroys a bitmap.</summary>
    /// <param name="bitmap">The bitmap.</param>
    [DllImport(Library, EntryPoint = "FPDFBitmap_Destroy")]
    public static extern void DestroyBitmap(IntPtr bitmap);
}
