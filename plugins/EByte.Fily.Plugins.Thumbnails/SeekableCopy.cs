namespace EByte.Fily.Plugins.Thumbnails;

/// <summary>Copies blob streams, which may not seek, to temporary files that do.</summary>
internal static class SeekableCopy
{
    /// <summary>Copies a stream to a temporary file that is deleted when the returned stream is disposed.</summary>
    /// <param name="content">The stream.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    /// <returns>The copy, positioned at its start.</returns>
    public static async Task<FileStream> CreateAsync(Stream content, CancellationToken cancellationToken)
    {
        var fileStream = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        try
        {
            await content.CopyToAsync(fileStream, cancellationToken);
            fileStream.Position = 0;
            return fileStream;
        }
        catch
        {
            await fileStream.DisposeAsync();
            throw;
        }
    }
}
