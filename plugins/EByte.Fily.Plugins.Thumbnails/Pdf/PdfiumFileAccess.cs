using System.Runtime.InteropServices;

namespace EByte.Fily.Plugins.Thumbnails.Pdf;

/// <summary>PDFium's <c>FPDF_FILEACCESS</c>: how PDFium reads a document block by block instead of from one buffer.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PdfiumFileAccess
{
    /// <summary>The file's length in bytes.</summary>
    public nuint FileLength;

    /// <summary>Reads <c>size</c> bytes at <c>position</c> into the buffer; returns 0 on failure.</summary>
    public delegate* unmanaged<IntPtr, nuint, byte*, nuint, int> GetBlock;

    /// <summary>Passed to <see cref="GetBlock"/> as its first argument.</summary>
    public IntPtr Parameter;
}
