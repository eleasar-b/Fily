using System.Text;
using EByte.Fily.Contracts.Previews;

namespace EByte.Fily.TestPlugins.FakeThumbnails;

/// <summary>A generator for <c>.slow</c> files that takes a minute unless it is cancelled, to keep every slot busy.</summary>
internal sealed class SlowThumbnailGenerator : IThumbnailGenerator
{
    /// <inheritdoc />
    public string Name => "Test.Slow";

    /// <inheritdoc />
    public int? GetPriority(string fileName, long size)
    {
        return fileName.EndsWith(".slow", StringComparison.OrdinalIgnoreCase) ? 0 : null;
    }

    /// <inheritdoc />
    public async Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
        return new GeneratedThumbnail(Encoding.UTF8.GetBytes(Name), "image/png");
    }
}
