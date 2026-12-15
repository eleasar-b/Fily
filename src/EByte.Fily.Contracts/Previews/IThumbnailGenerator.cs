namespace EByte.Fily.Contracts.Previews;

/// <summary>
/// Makes thumbnails of files. Any plug-in may register one or more. For each file the files plug-in asks
/// the generators that can make one, highest priority first and, at equal priority, in the order of their
/// names; the first thumbnail it gets is kept. Each thumbnail records which generators could make it, so
/// a generator that is added or removed later leads to a new thumbnail the next time it is needed.
/// </summary>
public interface IThumbnailGenerator
{
    /// <summary>
    /// Gets the generator's unique, stable name, such as <c>Fily.Thumbnails.Images</c>. Thumbnails record it:
    /// a new name, for example with a version added, has existing thumbnails made again.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Returns how well the generator suits a file, by its name and size alone. By convention a general
    /// generator answers 0 and one that specialises in a format, for example an office suite for its
    /// documents, answers 100.
    /// </summary>
    /// <param name="fileName">The file's name.</param>
    /// <param name="size">The file's size in bytes.</param>
    /// <returns>The priority, or null if the generator cannot make a thumbnail of the file.</returns>
    int? GetPriority(string fileName, long size);

    /// <summary>
    /// Makes a file's thumbnail: at most <paramref name="maxSize"/> pixels on its longest side, without
    /// metadata such as the location a photo was taken. The content comes from users: treat it as untrusted.
    /// </summary>
    /// <param name="content">The file's content, read once from the start; it may not support seeking.</param>
    /// <param name="fileName">The file's name.</param>
    /// <param name="maxSize">The most pixels on the thumbnail's longest side.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The thumbnail, or null if this file's content gives none, for example because it is damaged.</returns>
    Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken);
}
