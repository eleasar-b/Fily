using System.Text;
using EByte.Fily.Contracts.Previews;

namespace EByte.Fily.TestPlugins.FakeThumbnails;

/// <summary>A generator for <c>.flaky</c> files that throws the first time, as when reading the blob fails, and works after that.</summary>
internal sealed class FlakyThumbnailGenerator : IThumbnailGenerator
{
    private int _calls;

    /// <inheritdoc />
    public string Name => "Test.Flaky";

    /// <inheritdoc />
    public int? GetPriority(string fileName, long size)
    {
        return fileName.EndsWith(".flaky", StringComparison.OrdinalIgnoreCase) ? 0 : null;
    }

    /// <inheritdoc />
    public Task<GeneratedThumbnail?> GenerateAsync(Stream content, string fileName, int maxSize, CancellationToken cancellationToken)
    {
        return Interlocked.Increment(ref _calls) == 1
            ? throw new IOException("The blob could not be read this time.")
            : Task.FromResult<GeneratedThumbnail?>(new GeneratedThumbnail(Encoding.UTF8.GetBytes(Name), "image/png"));
    }
}
