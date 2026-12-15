namespace EByte.Fily.Host.Tests;

/// <summary>Images for the thumbnail tests.</summary>
internal static class TestImages
{
    /// <summary>A PNG of 600 × 400 pixels in one color.</summary>
    public static readonly byte[] Png600By400 = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAlgAAAGQCAIAAAD9V4nPAAAE0UlEQVR42u3VMQ0AAAgEsZeDWGb0YoKNJlVwy6WmAeCtSACAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQKAEQJghCoAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEARqgCAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIAEYIgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECgBECYIQSAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEAGCEABihCgAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQAYIQBGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCABGCAAXFs7oxckP0O2JAAAAAElFTkSuQmCC");

    /// <summary>A PDF whose first page is 600 × 300 points, without a valid cross-reference table: PDFium repairs it.</summary>
    public static readonly byte[] Pdf600By300 = System.Text.Encoding.ASCII.GetBytes(
        "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n"
        + "2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
        + "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 600 300]/Contents 4 0 R>>endobj\n"
        + "4 0 obj<</Length 24>>stream\n0 0 1 rg 50 50 200 100 re f\nendstream endobj\n"
        + "trailer<</Root 1 0 R>>\n%%EOF\n");

    /// <summary>Returns an MP3 file with an ID3v2.3 tag whose front cover is <see cref="Png600By400"/>.</summary>
    /// <returns>The file.</returns>
    public static byte[] CreateMp3WithCover()
    {
        using var memoryStream = new MemoryStream();
        var frameBody = new List<byte> { 0 };
        frameBody.AddRange("image/png\0\u0003\0"u8.ToArray());
        frameBody.AddRange(Png600By400);
        var tagSize = 10 + frameBody.Count;
        memoryStream.Write("ID3\u0003\0\0"u8);
        // The tag's size is "synchsafe": seven bits per byte.
        memoryStream.Write([(byte)((tagSize >> 21) & 0x7f), (byte)((tagSize >> 14) & 0x7f), (byte)((tagSize >> 7) & 0x7f), (byte)(tagSize & 0x7f)]);
        memoryStream.Write("APIC"u8);
        memoryStream.Write([(byte)(frameBody.Count >> 24), (byte)(frameBody.Count >> 16), (byte)(frameBody.Count >> 8), (byte)frameBody.Count, 0, 0]);
        memoryStream.Write(frameBody.ToArray());
        // Silent MPEG-1 Layer III frames, 128 kbit/s at 44.1 kHz: 417 bytes each.
        for (var frame = 0; frame < 4; frame++)
        {
            memoryStream.Write([0xff, 0xfb, 0x90, 0x00]);
            memoryStream.Write(new byte[413]);
        }

        return memoryStream.ToArray();
    }

    /// <summary>Returns an OpenDocument text file whose stored preview is <see cref="Png600By400"/>.</summary>
    /// <returns>The file.</returns>
    public static byte[] CreateOdtWithPreview()
    {
        using var memoryStream = new MemoryStream();
        using (var zipArchive = new System.IO.Compression.ZipArchive(memoryStream, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entryStream = zipArchive.CreateEntry("Thumbnails/thumbnail.png").Open();
            entryStream.Write(Png600By400);
        }

        return memoryStream.ToArray();
    }

    /// <summary>Returns the width and height of a WebP image, lossy or lossless.</summary>
    /// <param name="webp">The image.</param>
    /// <returns>The size in pixels.</returns>
    public static (int Width, int Height) GetWebpSize(byte[] webp)
    {
        var chunk = System.Text.Encoding.ASCII.GetString(webp, 12, 4);
        return chunk switch
        {
            "VP8 " => (BitConverter.ToUInt16(webp, 26) & 0x3fff, BitConverter.ToUInt16(webp, 28) & 0x3fff),
            "VP8L" => (1 + ((webp[21] | (webp[22] << 8)) & 0x3fff), 1 + (((webp[22] >> 6) | (webp[23] << 2) | ((webp[24] & 0xf) << 10)) & 0x3fff)),
            _ => throw new InvalidDataException($"Unexpected WebP chunk '{chunk}'."),
        };
    }
}
