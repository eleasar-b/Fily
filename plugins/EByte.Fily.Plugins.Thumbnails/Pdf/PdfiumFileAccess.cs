using System.Runtime.InteropServices;

namespace EByte.Fily.Plugins.Thumbnails.Pdf;

/// <summary>PDFium's <c>FPDF_FILEACCESS</c>: how PDFium reads a document block by block instead of from one buffer.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PdfiumFileAccess
{
    /// <summary>The file's length in bytes.</summary>
    public nuint FileLength;

    /// <summary>The native callback that reads <c>size</c> bytes at <c>position</c> into a buffer and returns 0 on failure.</summary>
    public IntPtr GetBlock;

    /// <summary>Passed to <see cref="GetBlock"/> as its first argument.</summary>
    public IntPtr Parameter;
}
