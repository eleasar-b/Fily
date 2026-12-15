using EByte.Fily.Contracts.Previews;
using NetVips;

namespace EByte.Fily.Plugins.Thumbnails;

/// <summary>Turns images into the thumbnails this plug-in hands out.</summary>
internal static class ThumbnailEncoder
{
    static ThumbnailEncoder()
    {
        IsAvailable = ModuleInitializer.VipsInitialized;
        if (IsAvailable)
        {
            // Uploads are untrusted: only loaders that are fuzzed and meant for untrusted input.
            global::NetVips.NetVips.BlockUntrusted = true;
            Cache.Max = 0;
        }
    }

    /// <summary>Gets a value indicating whether libvips could be loaded; without it this plug-in makes no thumbnails.</summary>
    public static bool IsAvailable { get; }

    /// <summary>Encodes an image, already scaled down, as WebP.</summary>
    /// <param name="image">The image.</param>
    /// <returns>The thumbnail.</returns>
    public static GeneratedThumbnail Encode(Image image)
    {
        // No metadata: a photo's GPS position must not leak through its thumbnail.
        return new GeneratedThumbnail(image.WebpsaveBuffer(q: 80, keep: Enums.ForeignKeep.None), "image/webp");
    }

    /// <summary>Scales an encoded image, such as an embedded cover or preview, down and encodes it as WebP.</summary>
    /// <param name="content">The encoded image.</param>
    /// <param name="maxSize">The longest edge in pixels.</param>
    /// <returns>The thumbnail.</returns>
    public static GeneratedThumbnail FromEncoded(byte[] content, int maxSize)
    {
        using var image = Image.ThumbnailBuffer(content, maxSize, height: maxSize, size: Enums.Size.Down);
        return Encode(image);
    }
}
