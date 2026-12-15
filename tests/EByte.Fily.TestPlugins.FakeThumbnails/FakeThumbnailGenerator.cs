using System.Text;
using EByte.Fily.Contracts.Previews;

namespace EByte.Fily.TestPlugins.FakeThumbnails;

/// <summary>A generator for one extension that throws, or answers its own name as the thumbnail's bytes.</summary>
/// <param name="name">The generator's name.</param>
/// <param name="extension">The extension it makes thumbnails for.</param>
/// <param name="priority">Its priority for those files.</param>
/// <param name="contentType">The content type it answers, or null to throw.</param>
internal sealed class FakeThumbnailGenerator(string name, string extension, int priority, string? contentType) : IThumbnailGenerator
{
    /// <inheritdoc />
    public string Name => name;

    /// <inheritdoc />
    public int? GetPriority(string fileName, long size)
    {
        return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? priority : null;
    }

    /// <inheritdoc />
    public Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken)
    {
        return contentType is null
            ? throw new InvalidOperationException("This generator always fails.")
            : Task.FromResult<GeneratedThumbnail?>(new GeneratedThumbnail(Encoding.UTF8.GetBytes(name), contentType));
    }
}
